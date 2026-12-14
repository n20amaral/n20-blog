using System.Net;
using Blog.Web.Auth;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.IdentityModel.Tokens;

namespace Blog.Tests;

/// <summary>
/// The publishing area sits behind Cloudflare Access at /admin. The app checks Access's token itself, so a request
/// that reaches the pod some other way gets nothing, and only the owners' emails may publish.
/// </summary>
public class AdminAccessTests(BlogFactory factory) : IClassFixture<BlogFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<HttpStatusCode> GetAdminAsync(string? token, string path = "/admin")
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        if (token is not null)
        {
            client.DefaultRequestHeaders.Add(CloudflareAccessDefaults.HeaderName, token);
        }
        return (await client.GetAsync(path, Ct)).StatusCode;
    }

    [Fact]
    public async Task Without_an_Access_token_admin_is_401()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, await GetAdminAsync(null));
    }

    public static TheoryData<string> BadTokens => new()
    {
        TestTokens.Create(audience: "another-app"),
        TestTokens.Create(issuer: "https://evil.cloudflareaccess.com"),
        TestTokens.Create(expires: DateTime.UtcNow.AddMinutes(-6)),
        TestTokens.Create(key: TestTokens.OtherKey),
        "not-a-jwt",
    };

    [Theory]
    [MemberData(nameof(BadTokens))]
    public async Task A_token_for_another_app_expired_or_not_signed_by_Access_is_401(string token)
    {
        Assert.Equal(HttpStatusCode.Unauthorized, await GetAdminAsync(token));
    }

    [Fact]
    public async Task Someone_Access_let_in_who_is_not_an_owner_is_403()
    {
        Assert.Equal(HttpStatusCode.Forbidden, await GetAdminAsync(TestTokens.Create("friend@example.com")));
    }

    [Theory]
    [InlineData(TestTokens.OwnerEmail)]
    [InlineData("OWNER@example.com")]
    public async Task An_owner_gets_the_publishing_area(string email)
    {
        var response = await factory.CreateSignedInClient(email).GetAsync("/admin", Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Publishing", await response.Content.ReadAsStringAsync(Ct));
    }

    [Fact]
    public async Task The_publishing_area_circuit_lives_under_admin_so_Access_covers_it_too()
    {
        // Access only protects /admin, so the editor's WebSocket must connect under /admin as well, and the hub
        // checks the same owner policy as the pages.
        Assert.Equal(HttpStatusCode.Unauthorized, await GetAdminAsync(null, "/admin/_blazor"));
        Assert.Equal(HttpStatusCode.Forbidden, await GetAdminAsync(TestTokens.Create("friend@example.com"), "/admin/_blazor"));
        var owner = await GetAdminAsync(TestTokens.Create(), "/admin/_blazor");
        Assert.NotEqual(HttpStatusCode.Unauthorized, owner);
        Assert.NotEqual(HttpStatusCode.Forbidden, owner);
        Assert.NotEqual(HttpStatusCode.NotFound, owner);
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/healthz")]
    [InlineData("/readyz")]
    [InlineData("/posts/anything")]
    public async Task Readers_and_probes_need_no_token(string path)
    {
        var status = await GetAdminAsync(null, path);

        Assert.NotEqual(HttpStatusCode.Unauthorized, status);
        Assert.NotEqual(HttpStatusCode.Forbidden, status);
    }

    [Fact]
    public void The_app_refuses_to_start_without_the_Access_application_settings()
    {
        using var noAccess = factory.WithWebHostBuilder(b => b.UseSetting("CloudflareAccess:Audience", ""));

        var error = Assert.ThrowsAny<Exception>(() => noAccess.CreateClient());

        Assert.Contains("Audience", error.ToString());
    }
}

public class DefaultHubTests(BlogFactory factory) : IClassFixture<BlogFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("/_blazor")]
    [InlineData("/_blazor/negotiate")]
    public async Task The_default_unprotected_circuit_hub_is_closed(string path)
    {
        // Blazor also maps its hub at /_blazor, outside Access. Nothing uses it, so nobody may open circuits there.
        var response = await factory.CreateClient().PostAsync(path, null, Ct);

        Assert.Equal(System.Net.HttpStatusCode.NotFound, response.StatusCode);
    }
}
