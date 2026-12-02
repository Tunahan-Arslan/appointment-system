using AppointmentSystem.Api.Common;
using AppointmentSystem.Api.Common.Errors;
using AppointmentSystem.Api.Data;
using AppointmentSystem.Api.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace AppointmentSystem.Api.Features.Auth;

public class AuthService(
    AppDbContext db,
    IPasswordHasher<User> passwordHasher,
    TokenService tokenService,
    TimeProvider timeProvider)
{
    /// <summary>
    /// Hash of a random password. Used when the email does not exist, so a failed login takes
    /// about the same time either way and response timing does not reveal which emails are registered.
    /// </summary>
    private static readonly Lazy<string> DummyHash = new(() =>
        new PasswordHasher<User>().HashPassword(null!, Guid.NewGuid().ToString()));

    public async Task<UserResponse> RegisterAsync(RegisterRequest request, CancellationToken ct)
    {
        var email = PasswordRules.NormalizeEmail(request.Email);
        if (await db.Users.AnyAsync(u => u.Email == email, ct))
        {
            throw new ConflictException("Email is already registered.");
        }

        var user = new User
        {
            FullName = request.FullName.Trim(),
            Email = email,
            PhoneNumber = request.PhoneNumber,
            PasswordHash = "",
            Role = Role.Customer, // Always Customer: the role is never taken from the request.
            CreatedAtUtc = timeProvider.GetUtcNow().UtcDateTime,
        };
        user.PasswordHash = passwordHasher.HashPassword(user, request.Password);
        db.Users.Add(user);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            // Two registrations with the same email at the same moment: the unique index decides.
            throw new ConflictException("Email is already registered.");
        }

        return UserResponse.From(user);
    }

    /// <summary>Returns null for unknown email, wrong password or inactive user (the caller cannot tell which).</summary>
    public async Task<AuthResponse?> LoginAsync(LoginRequest request, CancellationToken ct)
    {
        var email = PasswordRules.NormalizeEmail(request.Email);
        var user = await db.Users.Include(u => u.StaffProfile).SingleOrDefaultAsync(u => u.Email == email, ct);

        if (user is null)
        {
            passwordHasher.VerifyHashedPassword(null!, DummyHash.Value, request.Password);
            return null;
        }

        var result = passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.Password);
        if (result == PasswordVerificationResult.Failed || !user.IsActive)
        {
            return null;
        }

        if (result == PasswordVerificationResult.SuccessRehashNeeded)
        {
            // The hashing algorithm settings were upgraded since this hash was created.
            user.PasswordHash = passwordHasher.HashPassword(user, request.Password);
            await db.SaveChangesAsync(ct);
        }

        var (token, expiresAt) = tokenService.CreateAccessToken(user);
        return new AuthResponse(token, expiresAt, UserResponse.From(user));
    }

    /// <summary>Returns null if the user no longer exists or was deactivated after the token was issued.</summary>
    public async Task<UserResponse?> GetUserAsync(int userId, CancellationToken ct)
    {
        var user = await db.Users.AsNoTracking().Include(u => u.StaffProfile)
            .SingleOrDefaultAsync(u => u.Id == userId && u.IsActive, ct);
        return user is null ? null : UserResponse.From(user);
    }
}
