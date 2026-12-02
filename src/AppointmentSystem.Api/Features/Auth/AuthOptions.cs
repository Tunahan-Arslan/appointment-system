using System.ComponentModel.DataAnnotations;

namespace AppointmentSystem.Api.Features.Auth;

/// <summary>JWT settings. Issuer, audience and lifetime are in appsettings.json; the key is a secret.</summary>
public class JwtOptions
{
    public const string SectionName = "Jwt";

    [Required]
    public string Issuer { get; set; } = "";

    [Required]
    public string Audience { get; set; } = "";

    /// <summary>
    /// HMAC-SHA256 signing key. At least 32 characters (256 bits).
    /// Never in appsettings.json: user-secrets in development, environment variable elsewhere.
    /// </summary>
    [Required(ErrorMessage =
        "Jwt:SigningKey is missing. Set it with: dotnet user-secrets set \"Jwt:SigningKey\" \"<random-key>\"")]
    [MinLength(32, ErrorMessage = "Jwt:SigningKey must be at least 32 characters (256 bits).")]
    public string SigningKey { get; set; } = "";

    [Range(1, 24 * 60)]
    public int AccessTokenMinutes { get; set; } = 60;
}

/// <summary>
/// First admin account, created at startup only if no admin exists yet.
/// Both values come from user-secrets / environment variables; leaving them empty skips seeding.
/// </summary>
public class SeedAdminOptions
{
    public const string SectionName = "SeedAdmin";

    public string? Email { get; set; }
    public string? Password { get; set; }
    public string FullName { get; set; } = "Administrator";
}

/// <summary>Fixed-window limit for login attempts per client IP address.</summary>
public class LoginRateLimitOptions
{
    public const string SectionName = "RateLimiting:Login";
    public const string PolicyName = "login";

    [Range(1, 10_000)]
    public int PermitLimit { get; set; } = 5;

    [Range(1, 3600)]
    public int WindowSeconds { get; set; } = 60;
}
