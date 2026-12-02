using System.Security.Cryptography;
using AppointmentSystem.Api.Data;
using AppointmentSystem.Api.Notifications;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace AppointmentSystem.IntegrationTests.Infrastructure;

/// <summary>
/// Starts the real API in memory against a throw-away SQL Server database.
/// The database is created (with migrations) once per factory and dropped at the end.
/// Secrets (JWT key, admin password) are random per test run, so nothing is committed.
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

    public string JwtSigningKey { get; } = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
    public string AdminEmail { get; } = "admin@test.local";
    public string AdminPassword { get; } = Convert.ToBase64String(RandomNumberGenerator.GetBytes(18));

    /// <summary>Receives the notifications instead of the mock sender (see NotificationTests).</summary>
    public RecordingNotificationSender Notifications { get; } = new();

    /// <summary>High by default so normal tests are not throttled; the rate-limit test lowers it.</summary>
    protected virtual int LoginPermitLimit => 10_000;

    /// <summary>Connection string the API uses. The timeout test overrides it with a short command timeout.</summary>
    protected virtual string ApiConnectionString => ConnectionString;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // Added last, so it wins over appsettings and user-secrets: tests never touch the dev database.
        builder.ConfigureAppConfiguration(config => config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:AppointmentSystem"] = ApiConnectionString,
            ["Jwt:SigningKey"] = JwtSigningKey,
            ["SeedAdmin:Email"] = AdminEmail,
            ["SeedAdmin:Password"] = AdminPassword,
            ["RateLimiting:Login:PermitLimit"] = LoginPermitLimit.ToString(),
        }));

        // Controllers that exist only in the test assembly (see TestOnlyController).
        builder.ConfigureServices(services =>
        {
            services.AddControllers().AddApplicationPart(typeof(ApiFactory).Assembly);
            services.RemoveAll<INotificationSender>();
            services.AddSingleton<INotificationSender>(Notifications);
        });
    }

    public AppDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(ConnectionString).Options;
        return new AppDbContext(options);
    }

    /// <summary>
    /// The test database is created with a non-Turkish default collation on purpose (like the SQL Server
    /// container in CI). This proves that the migrations themselves give every text column Turkish_CI_AS,
    /// instead of relying on the server's default.
    /// </summary>
    public const string ServerDefaultCollationForTests = "SQL_Latin1_General_CP1_CI_AS";

    public async Task InitializeAsync()
    {
        var builder = new SqlConnectionStringBuilder(ConnectionString);
        var databaseName = builder.InitialCatalog;
        builder.InitialCatalog = "master";

        await using (var connection = new SqlConnection(builder.ConnectionString))
        {
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = $"CREATE DATABASE [{databaseName}] COLLATE {ServerDefaultCollationForTests}";
            await command.ExecuteNonQueryAsync();
        }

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
