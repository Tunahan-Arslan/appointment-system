using System.ComponentModel.DataAnnotations;
using AppointmentSystem.Api.Domain;

namespace AppointmentSystem.Api.Features.Auth;

/// <summary>
/// Self-registration. There is deliberately no Role property: the server always creates a Customer,
/// and unknown JSON fields such as "role" are ignored (no mass assignment).
/// </summary>
public record RegisterRequest(
    [Required, StringLength(100, MinimumLength = 2)] string FullName,
    [Required, EmailAddress, StringLength(256)] string Email,
    [Required, StringLength(128, MinimumLength = PasswordRules.MinLength)] string Password,
    [RegularExpression(PasswordRules.E164Pattern, ErrorMessage = "Phone number must be in E.164 format, e.g. +905551234567.")]
    string? PhoneNumber);

public record LoginRequest(
    [Required, EmailAddress] string Email,
    [Required] string Password);

/// <summary>StaffId is set only for staff users (needed e.g. to edit their own working hours).</summary>
public record UserResponse(int Id, string FullName, string Email, string? PhoneNumber, string Role, int? StaffId)
{
    /// <summary>Load <see cref="User.StaffProfile"/> first, otherwise StaffId is null.</summary>
    public static UserResponse From(User user) =>
        new(user.Id, user.FullName, user.Email, user.PhoneNumber, user.Role.ToString(), user.StaffProfile?.Id);
}

public record AuthResponse(string AccessToken, DateTimeOffset ExpiresAt, UserResponse User);

public static class PasswordRules
{
    public const int MinLength = 8;
    public const string E164Pattern = @"^\+[1-9]\d{7,14}$";

    /// <summary>Emails are compared and stored in lower case.</summary>
    public static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();
}
