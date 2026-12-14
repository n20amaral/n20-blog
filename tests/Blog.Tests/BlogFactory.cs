using Blog.Web.Auth;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace Blog.Tests;

/// <summary>
/// The app in memory, as Kubernetes and the browser would reach it, on its own test database, behind a test
/// Cloudflare Access whose signing keys come from <see cref="TestTokens"/>.
/// </summary>
public class BlogFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public PostgresDatabase Database { get; } = new();

    public ValueTask InitializeAsync() => Database.InitializeAsync();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:Blog", Database.ConnectionString);
        builder.UseSetting("CloudflareAccess:TeamDomain", TestTokens.TeamDomain);
        builder.UseSetting("CloudflareAccess:Audience", TestTokens.Audience);
        builder.UseSetting("Blog:Owners:0", TestTokens.OwnerEmail);

        builder.ConfigureTestServices(services =>
            services.PostConfigure<JwtBearerOptions>(CloudflareAccessDefaults.AuthenticationScheme, o =>
            {
                var config = new OpenIdConnectConfiguration { Issuer = TestTokens.TeamDomain };
                config.SigningKeys.Add(TestTokens.SigningKey);
                o.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(config);
            }));
    }

    /// <summary>Sends requests as Cloudflare Access would after <paramref name="email"/> logged in.</summary>
    public HttpClient CreateSignedInClient(string email = TestTokens.OwnerEmail)
    {
        var client = CreateClient(new() { AllowAutoRedirect = false });
        client.DefaultRequestHeaders.Add(CloudflareAccessDefaults.HeaderName, TestTokens.Create(email));
        return client;
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await Database.DisposeAsync();
        GC.SuppressFinalize(this);
    }
}
