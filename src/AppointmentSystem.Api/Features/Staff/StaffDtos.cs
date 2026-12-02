using System.ComponentModel.DataAnnotations;
using AppointmentSystem.Api.Features.Auth;

namespace AppointmentSystem.Api.Features.Staff;

/// <summary>
/// Public view of a staff member. Email and phone number are deliberately not included,
/// because this endpoint is anonymous.
/// </summary>
public record StaffResponse(int Id, string FullName, string? Title, bool IsActive, List<StaffServiceItem> Services);

public record StaffServiceItem(int Id, string Name);

/// <summary>
/// Admin view of a staff member, including contact details (needed to edit them without losing data).
/// <c>InactiveServices</c>: assignments to deactivated services; kept and offered again on reactivation (D-47).
/// </summary>
public record StaffDetailsResponse(
    int Id,
    string FullName,
    string Email,
    string? PhoneNumber,
    string? Title,
    bool IsActive,
    List<StaffServiceItem> Services,
    List<StaffServiceItem> InactiveServices);

/// <summary>Creates a user with role Staff and the staff profile. Only admins can call this.</summary>
public record CreateStaffRequest(
    [Required, StringLength(100, MinimumLength = 2)] string FullName,
    [Required, EmailAddress, StringLength(256)] string Email,
    [Required, StringLength(128, MinimumLength = PasswordRules.MinLength)] string Password,
    [RegularExpression(PasswordRules.E164Pattern, ErrorMessage = "Phone number must be in E.164 format, e.g. +905551234567.")]
    string? PhoneNumber,
    [StringLength(100)] string? Title);

/// <summary>Setting IsActive to false deactivates the staff member and their login.</summary>
public record UpdateStaffRequest(
    [Required, StringLength(100, MinimumLength = 2)] string FullName,
    [RegularExpression(PasswordRules.E164Pattern, ErrorMessage = "Phone number must be in E.164 format, e.g. +905551234567.")]
    string? PhoneNumber,
    [StringLength(100)] string? Title,
    bool IsActive);

/// <summary>Replaces the list of active services this staff member offers; inactive assignments are kept.</summary>
public record SetStaffServicesRequest([Required] List<int> ServiceIds);

public record WorkingHoursResponse(DayOfWeek DayOfWeek, TimeOnly StartTime, TimeOnly EndTime);

/// <summary>One shift on one weekday, in local business time. Times like "09:00".</summary>
public record WorkingDayRequest(DayOfWeek DayOfWeek, TimeOnly StartTime, TimeOnly EndTime);

/// <summary>
/// The whole weekly schedule. Days that are not listed are days off.
/// An empty list means the staff member does not work at all.
/// </summary>
public record SetWorkingHoursRequest([Required] List<WorkingDayRequest> Days);
