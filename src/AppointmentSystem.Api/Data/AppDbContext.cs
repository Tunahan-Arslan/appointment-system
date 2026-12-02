using AppointmentSystem.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace AppointmentSystem.Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    /// <summary>
    /// Case-insensitive, accent-sensitive Turkish comparison: "SAÇ KESİMİ" = "saç kesimi",
    /// but "SERVICE" &lt;&gt; "service" (in Turkish the lower case of I is ı). See decision D-29.
    /// </summary>
    public const string Collation = "Turkish_CI_AS";

    public DbSet<User> Users => Set<User>();
    public DbSet<StaffMember> StaffMembers => Set<StaffMember>();
    public DbSet<Service> Services => Set<Service>();
    public DbSet<StaffMemberService> StaffMemberServices => Set<StaffMemberService>();
    public DbSet<WorkingHours> WorkingHours => Set<WorkingHours>();
    public DbSet<Appointment> Appointments => Set<Appointment>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Picks up every IEntityTypeConfiguration<T> in Data/Configurations.
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // Set on every text column, not only as the database default: changing the database default
        // does not change existing columns, and a server's default (e.g. Latin1 in the CI container)
        // must not decide how names are compared.
        configurationBuilder.Properties<string>().UseCollation(Collation);

        // All DateTime values in this model are UTC. SQL Server's datetime2 does not store the
        // kind, so without this, values read back would have DateTimeKind.Unspecified.
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
        configurationBuilder.Properties<DateTime?>().HaveConversion<UtcDateTimeConverter>();
    }
}
