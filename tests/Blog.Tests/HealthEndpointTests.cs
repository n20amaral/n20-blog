using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Blog.Tests;

/// <summary>Kubernetes probes: /healthz restarts a stuck pod, /readyz takes a pod out of the Service.</summary>
public class HealthEndpointTests(BlogFactory factory) : IClassFixture<BlogFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("/healthz")]
    [InlineData("/readyz")]
    public async Task Health_endpoint_returns_200_with_Healthy(string path)
    {
        var response = await factory.CreateClient().GetAsync(path, Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync(Ct));
    }

    [Fact]
    public async Task Failing_readiness_check_makes_readyz_503_but_leaves_healthz_200()
    {
        var client = factory.WithWebHostBuilder(b => b.ConfigureTestServices(services =>
            services.AddHealthChecks().AddCheck("not-ready", () => HealthCheckResult.Unhealthy(), tags: ["ready"])))
            .CreateClient();

        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await client.GetAsync("/readyz", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/healthz", Ct)).StatusCode);
    }
}

public class ReadinessWithoutDatabaseTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Unreachable_database_makes_readyz_503_but_leaves_healthz_200()
    {
        // Nothing listens on port 1, like a Postgres primary in the middle of a failover: the pod leaves the
        // Service, but Kubernetes doesn't restart it.
        await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b
            .UseSetting("ConnectionStrings:Blog", "Host=127.0.0.1;Port=1;Username=x;Password=x;Timeout=2")
            .UseSetting("CloudflareAccess:TeamDomain", TestTokens.TeamDomain)
            .UseSetting("CloudflareAccess:Audience", TestTokens.Audience));
        var client = factory.CreateClient();

        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await client.GetAsync("/readyz", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/healthz", Ct)).StatusCode);
    }
}
