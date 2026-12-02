using AppointmentSystem.Api.Data;
using AppointmentSystem.Api.Domain;
using AppointmentSystem.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace AppointmentSystem.IntegrationTests;

/// <summary>
/// Verifies that the migrations produce the schema described in docs/database.md
/// and that the database itself enforces the basic rules (check constraints, unique indexes).
/// </summary>
[Collection(ApiCollection.Name)]
public class DatabaseSchemaTests(ApiFactory factory)
{
    [Fact]
    public void Tests_use_an_isolated_database()
    {
        using var db = factory.CreateDbContext();

        Assert.StartsWith("AppointmentSystem_Tests_", db.Database.GetDbConnection().Database);
    }

    [Fact]
    public async Task All_migrations_are_applied_and_model_matches_migrations()
    {
        await using var db = factory.CreateDbContext();

        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        // Fails if someone changes an entity but forgets to add a migration.
        Assert.False(db.Database.HasPendingModelChanges());
    }

    [Fact]
    public async Task All_tables_exist()
    {
        await using var db = factory.CreateDbContext();

        var tables = await db.Database
            .SqlQueryRaw<string>("SELECT name AS [Value] FROM sys.tables WHERE name <> '__EFMigrationsHistory'")
            .ToListAsync();

        Assert.Equivalent(
            new[] { "Users", "Staff", "Services", "StaffServices", "WorkingHours", "Appointments" },
            tables);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-15)]
    [InlineData(7)] // not a multiple of 5
    public async Task Service_with_invalid_duration_is_rejected_by_database(int durationMinutes)
    {
        await using var db = factory.CreateDbContext();
        db.Services.Add(new Service { Name = Unique("Service"), DurationMinutes = durationMinutes, Price = 100 });

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Working_hours_ending_before_they_start_are_rejected_by_database()
    {
        await using var db = factory.CreateDbContext();
        var staff = NewStaffMember();
        staff.WorkingHours.Add(new WorkingHours
        {
            DayOfWeek = DayOfWeek.Monday,
            StartTime = new TimeOnly(18, 0),
            EndTime = new TimeOnly(9, 0),
        });
        db.StaffMembers.Add(staff);

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Duplicate_email_is_rejected_by_database()
    {
        var email = $"{Guid.NewGuid():N}@example.com";

        await using (var db = factory.CreateDbContext())
        {
            db.Users.Add(NewUser(email, Role.Customer));
            await db.SaveChangesAsync();
        }

        await using (var db = factory.CreateDbContext())
        {
            db.Users.Add(NewUser(email, Role.Customer));
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        }
    }

    [Fact]
    public async Task Appointment_round_trip_keeps_utc_times_price_snapshot_and_row_version()
    {
        var start = new DateTime(2030, 1, 7, 7, 0, 0, DateTimeKind.Utc);
        int appointmentId;

        await using (var db = factory.CreateDbContext())
        {
            var service = new Service { Name = Unique("Haircut"), DurationMinutes = 45, Price = 500m };
            var appointment = new Appointment
            {
                Customer = NewUser($"{Guid.NewGuid():N}@example.com", Role.Customer),
                StaffMember = NewStaffMember(),
                Service = service,
                StartUtc = start,
                EndUtc = start.AddMinutes(service.DurationMinutes),
                Price = service.Price,
                CreatedAtUtc = DateTime.UtcNow,
            };
            db.Appointments.Add(appointment);
            await db.SaveChangesAsync();
            appointmentId = appointment.Id;
        }

        await using (var db = factory.CreateDbContext())
        {
            var saved = await db.Appointments.SingleAsync(a => a.Id == appointmentId);

            Assert.Equal(DateTimeKind.Utc, saved.StartUtc.Kind);
            Assert.Equal(start, saved.StartUtc);
            Assert.Equal(start.AddMinutes(45), saved.EndUtc);
            Assert.Equal(500m, saved.Price);
            Assert.Equal(AppointmentStatus.Scheduled, saved.Status);
            Assert.NotEmpty(saved.RowVersion);
        }
    }

    [Fact]
    public async Task Staff_overlap_index_only_contains_scheduled_appointments()
    {
        await using var db = factory.CreateDbContext();

        var filter = await db.Database
            .SqlQueryRaw<string>(
                "SELECT filter_definition AS [Value] FROM sys.indexes WHERE name = 'IX_Appointments_Staff_Scheduled'")
            .SingleAsync();

        Assert.Equal("([Status]=(1))", filter);
    }

    [Fact]
    public async Task Every_text_column_uses_turkish_collation_even_if_database_default_differs()
    {
        await using var db = factory.CreateDbContext();

        var databaseDefault = await db.Database
            .SqlQueryRaw<string>("SELECT CONVERT(nvarchar(128), DATABASEPROPERTYEX(DB_NAME(), 'Collation')) AS [Value]")
            .SingleAsync();
        var columns = await db.Database
            .SqlQueryRaw<ColumnCollation>("""
                SELECT t.name AS TableName, c.name AS ColumnName, c.collation_name AS CollationName
                FROM sys.columns c JOIN sys.tables t ON t.object_id = c.object_id
                WHERE c.collation_name IS NOT NULL AND t.name <> '__EFMigrationsHistory'
                """)
            .ToListAsync();

        // The database was deliberately created with another default (see ApiFactory).
        Assert.Equal(ApiFactory.ServerDefaultCollationForTests, databaseDefault);
        Assert.NotEmpty(columns);
        Assert.All(columns, c => Assert.Equal(AppDbContext.Collation, c.CollationName));
    }

    [Theory]
    [InlineData("SAÇ KESİMİ", "saç kesimi")]   // Turkish dotted İ / i
    [InlineData("KIRPIK", "kırpık")]           // Turkish dotless I / ı
    public async Task Service_names_are_compared_with_turkish_rules(string upper, string lower)
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        await using (var db = factory.CreateDbContext())
        {
            db.Services.Add(new Service { Name = $"{lower} {suffix}", DurationMinutes = 30, Price = 100 });
            await db.SaveChangesAsync();
        }

        await using (var db = factory.CreateDbContext())
        {
            db.Services.Add(new Service { Name = $"{upper} {suffix}", DurationMinutes = 30, Price = 100 });
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync()); // same name for the unique index
        }
    }

    private record ColumnCollation(string TableName, string ColumnName, string CollationName);

    private static string Unique(string prefix) => $"{prefix} {Guid.NewGuid():N}";

    private static User NewUser(string email, Role role) => new()
    {
        FullName = "Test User",
        Email = email,
        PasswordHash = "not-a-real-hash",
        Role = role,
        CreatedAtUtc = DateTime.UtcNow,
    };

    private static StaffMember NewStaffMember() => new()
    {
        User = NewUser($"{Guid.NewGuid():N}@example.com", Role.Staff),
        Title = "Stylist",
    };
}
