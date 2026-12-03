using AppointmentSystem.Api.Common;
using AppointmentSystem.Api.Common.Errors;
using AppointmentSystem.Api.Data;
using AppointmentSystem.Api.Domain;
using AppointmentSystem.Api.Features.Appointments;
using AppointmentSystem.Api.Features.Auth;
using AppointmentSystem.Api.Features.Services;
using AppointmentSystem.Api.Features.Staff;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace AppointmentSystem.Api.Features.Demo;

/// <summary>The one password for every demo account. Never in the repository: user-secrets / .env (D-56).</summary>
public class DemoDataOptions
{
    public const string SectionName = "DemoData";

    public string? Password { get; set; }
}

/// <summary>
/// Optional sample data, so a fresh installation does not open on an empty screen (D-55).
/// Runs only when <c>Database:SeedDemoData</c> is true AND the database has no services at all, so it never
/// touches a database that is in use and never duplicates itself. Everything is created through the same
/// application services the API uses, so every business rule (working hours, slot grid, overlaps, future
/// times) applies to the sample appointments too.
/// </summary>
public class DemoDataSeeder(
    AppDbContext db,
    ServiceCatalog services,
    StaffDirectory staffDirectory,
    AuthService auth,
    AppointmentService appointments,
    BusinessCalendar calendar,
    TimeProvider timeProvider,
    IOptions<DemoDataOptions> options,
    ILogger<DemoDataSeeder> logger)
{
    public const string EnabledKey = "Database:SeedDemoData";

    // Made-up people; example.com is reserved for examples and never delivers mail.
    private static readonly DemoService[] DemoServices =
    [
        new("Saç kesimi", "Yıkama ve fön dahil.", 30, 400m),
        new("Sakal tıraşı", "Sıcak havlu ile.", 20, 250m),
        new("Saç boyama", "Tek renk, bakım kremi dahil.", 90, 1200m),
        new("Fön", null, 30, 300m),
        new("Cilt bakımı", "Temizlik ve nem bakımı.", 60, 900m),
    ];

    private static readonly DemoStaff[] DemoStaffMembers =
    [
        new("Elif Yıldız", "elif.yildiz@example.com", "Kuaför", ["Saç kesimi", "Saç boyama", "Fön"],
            [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday],
            new TimeOnly(9, 0), new TimeOnly(18, 0)),
        new("Can Aydın", "can.aydin@example.com", "Berber", ["Saç kesimi", "Sakal tıraşı"],
            [DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday],
            new TimeOnly(10, 0), new TimeOnly(19, 0)),
        new("Zeynep Koç", "zeynep.koc@example.com", "Cilt bakım uzmanı", ["Cilt bakımı", "Fön"],
            [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday],
            new TimeOnly(9, 0), new TimeOnly(17, 0)),
    ];

    private static readonly (string Name, string Email)[] DemoCustomers =
    [
        ("Ayşe Demir", "ayse.demir@example.com"),
        ("Mehmet Kaya", "mehmet.kaya@example.com"),
        ("Deniz Şahin", "deniz.sahin@example.com"),
    ];

    /// <summary>Staff index, customer index, service, n-th working day of that staff member from tomorrow, local time.</summary>
    private static readonly (int Staff, int Customer, string Service, int WorkingDay, TimeOnly Time)[] DemoAppointments =
    [
        (0, 0, "Saç kesimi", 0, new TimeOnly(10, 0)),
        (0, 1, "Saç boyama", 0, new TimeOnly(13, 30)),
        (1, 1, "Sakal tıraşı", 0, new TimeOnly(11, 0)),
        (1, 2, "Saç kesimi", 1, new TimeOnly(15, 0)),
        (2, 0, "Cilt bakımı", 1, new TimeOnly(14, 0)),
        (0, 2, "Fön", 2, new TimeOnly(9, 30)),
        (2, 1, "Cilt bakımı", 3, new TimeOnly(10, 0)),
    ];

    public static IEnumerable<string> DemoEmails =>
        DemoStaffMembers.Select(s => s.Email).Concat(DemoCustomers.Select(c => c.Email));

    public async Task SeedAsync(CancellationToken ct = default)
    {
        if (await db.Services.AnyAsync(ct))
        {
            logger.LogInformation("Demo data skipped: the database already has services.");
            return;
        }

        var password = options.Value.Password;
        if (string.IsNullOrWhiteSpace(password) || password.Length < PasswordRules.MinLength)
        {
            logger.LogWarning(
                "{Setting} is true, but DemoData:Password is missing or shorter than {MinLength} characters. " +
                "No demo data was added. Set it with: dotnet user-secrets set \"DemoData:Password\" \"<password>\" " +
                "--project src/AppointmentSystem.Api (Docker: DEMO_PASSWORD in .env).",
                EnabledKey, PasswordRules.MinLength);
            return;
        }

        var emails = DemoEmails.ToList();
        if (await db.Users.AnyAsync(u => emails.Contains(u.Email), ct))
        {
            logger.LogWarning("Demo data skipped: a demo account email is already registered.");
            return;
        }

        var serviceIds = new Dictionary<string, int>();
        foreach (var s in DemoServices)
        {
            var created = await services.CreateAsync(new CreateServiceRequest(s.Name, s.Description, s.DurationMinutes, s.Price), ct);
            serviceIds[s.Name] = created.Id;
        }

        var staffIds = new List<int>();
        foreach (var s in DemoStaffMembers)
        {
            var created = await staffDirectory.CreateAsync(new CreateStaffRequest(s.Name, s.Email, password, null, s.Title), ct);
            await staffDirectory.SetServicesAsync(created.Id, new SetStaffServicesRequest(s.Services.Select(n => serviceIds[n]).ToList()), ct);
            await staffDirectory.SetWorkingHoursAsync(created.Id,
                new SetWorkingHoursRequest(s.Days.Select(d => new WorkingDayRequest(d, s.Start, s.End)).ToList()), ct);
            staffIds.Add(created.Id);
        }

        // Customers without phone numbers: invented numbers could belong to real people.
        var customerIds = new List<int>();
        foreach (var (name, email) in DemoCustomers)
        {
            customerIds.Add((await auth.RegisterAsync(new RegisterRequest(name, email, password, null), ct)).Id);
        }

        // Booked like an admin would, through the normal booking code: locks and every rule apply.
        var admin = new Caller(0, Role.Admin);
        var booked = 0;
        foreach (var a in DemoAppointments)
        {
            var start = LocalStart(DemoStaffMembers[a.Staff].Days, a.WorkingDay, a.Time);
            try
            {
                await appointments.BookAsync(admin,
                    new BookAppointmentRequest(staffIds[a.Staff], serviceIds[a.Service], start, Notes: null, customerIds[a.Customer]), ct);
                booked++;
            }
            catch (AppException ex)
            {
                // Should not happen with the data above; if a rule says no, the rule wins.
                logger.LogWarning("Demo appointment at {Start} was not created: {Reason}", start, ex.Message);
            }
        }

        logger.LogInformation(
            "Demo data added: {Services} services, {Staff} staff members, {Customers} customers, {Appointments} appointments.",
            DemoServices.Length, DemoStaffMembers.Length, DemoCustomers.Length, booked);
    }

    /// <summary>The n-th day (0 = first) from tomorrow on which the staff member works, at a local business time.</summary>
    private DateTimeOffset LocalStart(DayOfWeek[] workingDays, int n, TimeOnly time)
    {
        var today = DateOnly.FromDateTime(calendar.ToLocal(timeProvider.GetUtcNow().UtcDateTime).DateTime);
        var day = today.AddDays(1);
        for (var found = -1; ; day = day.AddDays(1))
        {
            if (workingDays.Contains(day.DayOfWeek) && ++found == n)
            {
                break;
            }
        }

        var local = day.ToDateTime(time);
        return new DateTimeOffset(local, calendar.TimeZone.GetUtcOffset(local));
    }

    private record DemoService(string Name, string? Description, int DurationMinutes, decimal Price);

    private record DemoStaff(
        string Name, string Email, string Title, string[] Services, DayOfWeek[] Days, TimeOnly Start, TimeOnly End);
}
