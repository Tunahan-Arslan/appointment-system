using AppointmentSystem.Api.Data;
using AppointmentSystem.Api.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace AppointmentSystem.Api.Features.Auth;

/// <summary>
/// Creates the first admin at startup from configuration (user-secrets / environment variables).
/// Idempotent: does nothing if any admin already exists.
/// </summary>
public class AdminSeeder(
    AppDbContext db,
    IPasswordHasher<User> passwordHasher,
    IOptions<SeedAdminOptions> options,
    TimeProvider timeProvider,
    ILogger<AdminSeeder> logger)
{
    public async Task SeedAsync(CancellationToken ct = default)
    {
        if (await db.Users.AnyAsync(u => u.Role == Role.Admin, ct))
        {
            return;
        }

        var seed = options.Value;
        if (string.IsNullOrWhiteSpace(seed.Email) || string.IsNullOrWhiteSpace(seed.Password))
        {
            logger.LogWarning(
                "No admin exists and SeedAdmin:Email / SeedAdmin:Password are not configured. " +
                "Starting without an admin account.");
            return;
        }

        if (seed.Password.Length < PasswordRules.MinLength)
        {
            throw new InvalidOperationException(
                $"SeedAdmin:Password must be at least {PasswordRules.MinLength} characters.");
        }

        var email = PasswordRules.NormalizeEmail(seed.Email);
        if (await db.Users.AnyAsync(u => u.Email == email, ct))
        {
            // Never silently promote an existing account to admin.
            logger.LogWarning("SeedAdmin:Email {Email} belongs to an existing non-admin user. Admin not created.", email);
            return;
        }

        var admin = new User
        {
            FullName = seed.FullName,
            Email = email,
            PasswordHash = "",
            Role = Role.Admin,
            CreatedAtUtc = timeProvider.GetUtcNow().UtcDateTime,
        };
        admin.PasswordHash = passwordHasher.HashPassword(admin, seed.Password);
        db.Users.Add(admin);
        await db.SaveChangesAsync(ct);

        logger.LogInformation("Seeded admin account {Email}.", email);
    }
}
