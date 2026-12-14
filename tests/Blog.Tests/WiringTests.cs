using Blog.Core;
using Blog.Web.Data;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Blog.Tests;

/// <summary>How the app is put together for several replicas.</summary>
public class WiringTests(BlogFactory factory) : IClassFixture<BlogFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public void Posts_come_from_Postgres()
    {
        Assert.IsType<EfPostStore>(factory.Services.GetRequiredService<IPostStore>());
    }

    [Fact]
    public async Task Data_Protection_keys_live_in_Postgres_so_every_replica_shares_them()
    {
        // Antiforgery tokens and the publishing area's cookies are protected by these keys. In the cluster the
        // root filesystem is read-only and every pod is separate, so they must be in the database.
        factory.Services.GetRequiredService<IDataProtectionProvider>().CreateProtector("test").Protect("x");

        await using var connection = new NpgsqlConnection(factory.Database.ConnectionString);
        await connection.OpenAsync(Ct);
        await using var count = new NpgsqlCommand("SELECT count(*) FROM data_protection_keys", connection);

        Assert.True((long)(await count.ExecuteScalarAsync(Ct))! > 0);
    }

    [Fact]
    public void The_app_refuses_to_start_without_a_connection_string()
    {
        using var noDatabase = new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program>();

        var error = Assert.ThrowsAny<Exception>(() => noDatabase.Services);

        Assert.Contains("ConnectionStrings:Blog", error.ToString());
    }
}
