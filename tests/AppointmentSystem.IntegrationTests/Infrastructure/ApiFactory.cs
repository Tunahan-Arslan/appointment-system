using AppointmentSystem.Api.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace AppointmentSystem.IntegrationTests.Infrastructure;

/// <summary>
/// Starts the real API in memory against a throw-away SQL Server database.
/// The database is created (with migrations) once per test run and dropped at the end.
/// </summary>
public class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    /// <summary>
    /// Server to run the tests against. CI sets TEST_SQLSERVER (SQL Server container);
    /// locally the default instance with Windows authentication is used. No password in code.
    /// </summary>
    private const string LocalServer = "Server=.;Trusted_Connection=True;TrustServerCertificate=True";

    public string ConnectionString { get; } = new SqlConnectionStringBuilder(
        Environment.GetEnvironmentVariable("TEST_SQLSERVER") ?? LocalServer)
    {
        InitialCatalog = $"AppointmentSystem_Tests_{Guid.NewGuid():N}",
    }.ConnectionString;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // Added last, so it wins over appsettings and user-secrets: tests never touch the dev database.
        builder.ConfigureAppConfiguration(config => config.AddInMemoryCollection(
            new Dictionary<string, string?> { ["ConnectionStrings:AppointmentSystem"] = ConnectionString }));
    }

    public AppDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(ConnectionString).Options;
        return new AppDbContext(options);
    }

    public async Task InitializeAsync()
    {
        await using var db = CreateDbContext();
        await db.Database.MigrateAsync();
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await using (var db = CreateDbContext())
        {
            await db.Database.EnsureDeletedAsync();
        }

        await base.DisposeAsync();
    }
}

/// <summary>All integration test classes share one <see cref="ApiFactory"/> (one database).</summary>
[CollectionDefinition(Name)]
public class ApiCollection : ICollectionFixture<ApiFactory>
{
    public const string Name = "Api";
}
