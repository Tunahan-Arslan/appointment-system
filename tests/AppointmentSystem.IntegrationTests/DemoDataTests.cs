using System.Collections.Concurrent;
using System.Security.Cryptography;
using AppointmentSystem.Api.Domain;
using AppointmentSystem.Api.Features.Demo;
using AppointmentSystem.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace AppointmentSystem.IntegrationTests;

/// <summary>API with demo data switched on; the password is random per run (never in code).</summary>
public class DemoDataApiFactory : ApiFactory
{
    public string DemoPassword { get; } = Convert.ToBase64String(RandomNumberGenerator.GetBytes(18));

    protected virtual string? ConfiguredDemoPassword => DemoPassword;

    public TestLoggerProvider Logs { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureAppConfiguration(config => config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            [DemoDataSeeder.EnabledKey] = "true",
            ["DemoData:Password"] = ConfiguredDemoPassword,
        }));
        builder.ConfigureLogging(logging => logging.AddProvider(Logs));
    }
}

/// <summary>Demo data switched on, but no password configured.</summary>
public class DemoDataWithoutPasswordApiFactory : DemoDataApiFactory
{
    protected override string? ConfiguredDemoPassword => null;
}

public class DemoDataTests(DemoDataApiFactory factory) : IClassFixture<DemoDataApiFactory>
{
    [Fact]
    public async Task Startup_fills_an_empty_database_with_usable_demo_data()
    {
        _ = factory.CreateClient(); // starts the host, which runs the seeder

        await using var db = factory.CreateDbContext();
        Assert.Equal(5, await db.Services.CountAsync());
        Assert.Equal(3, await db.StaffMembers.CountAsync());
        Assert.Equal(3, await db.Users.CountAsync(u => u.Role == Role.Customer));
        Assert.True(await db.WorkingHours.AnyAsync());

        // Every sample appointment went through the booking rules: all of them were accepted and lie ahead.
        var appointments = await db.Appointments.ToListAsync();
        Assert.Equal(7, appointments.Count);
        Assert.All(appointments, a =>
        {
            Assert.Equal(AppointmentStatus.Scheduled, a.Status);
            Assert.True(a.StartUtc > DateTime.UtcNow);
        });

        // The configured password opens both a staff and a customer account.
        await factory.CreateClient().AuthenticateAsync("elif.yildiz@example.com", factory.DemoPassword);
        await factory.CreateClient().AuthenticateAsync("ayse.demir@example.com", factory.DemoPassword);
    }

    [Fact]
    public async Task Running_the_seeder_again_adds_nothing()
    {
        _ = factory.CreateClient();
        await using var before = factory.CreateDbContext();
        var counts = await CountsAsync(before);

        using (var scope = factory.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<DemoDataSeeder>().SeedAsync();
        }

        await using var after = factory.CreateDbContext();
        Assert.Equal(counts, await CountsAsync(after));
        Assert.Contains(factory.Logs.Messages, m => m.Contains("already has services"));
    }

    private static async Task<(int, int, int, int)> CountsAsync(Api.Data.AppDbContext db) => (
        await db.Services.CountAsync(),
        await db.StaffMembers.CountAsync(),
        await db.Users.CountAsync(),
        await db.Appointments.CountAsync());
}

public class DemoDataWithoutPasswordTests(DemoDataWithoutPasswordApiFactory factory)
    : IClassFixture<DemoDataWithoutPasswordApiFactory>
{
    [Fact]
    public async Task Without_a_password_nothing_is_added_and_a_warning_is_logged()
    {
        _ = factory.CreateClient();

        await using var db = factory.CreateDbContext();
        Assert.False(await db.Services.AnyAsync());
        Assert.False(await db.Users.AnyAsync(u => u.Role != Role.Admin));
        Assert.Contains(factory.Logs.Entries,
            e => e.Level == LogLevel.Warning && e.Message.Contains("DemoData:Password") && e.Message.Contains("No demo data"));
    }
}

/// <summary>Keeps every log entry in memory, so tests can assert on what the API logged.</summary>
public sealed class TestLoggerProvider : ILoggerProvider
{
    public ConcurrentQueue<(LogLevel Level, string Message)> Entries { get; } = new();

    public IEnumerable<string> Messages => Entries.Select(e => e.Message);

    public ILogger CreateLogger(string categoryName) => new Logger(this);

    public void Dispose()
    {
    }

    private sealed class Logger(TestLoggerProvider provider) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) =>
            provider.Entries.Enqueue((logLevel, formatter(state, exception)));
    }
}
