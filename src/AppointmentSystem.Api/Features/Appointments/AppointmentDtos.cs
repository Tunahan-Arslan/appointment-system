using System.ComponentModel.DataAnnotations;
using AppointmentSystem.Api.Domain;

namespace AppointmentSystem.Api.Features.Appointments;

/// <summary>
/// Start must include an offset, e.g. "2030-01-07T10:00:00+03:00".
/// CustomerId is used only when an admin books for a customer; for customers it is ignored
/// and the id from the token is used.
/// </summary>
public record BookAppointmentRequest(
    int StaffId,
    int ServiceId,
    DateTimeOffset Start,
    [StringLength(500)] string? Notes,
    int? CustomerId);

/// <summary>Moves the appointment; StaffId is optional (null = same staff member).</summary>
public record RescheduleAppointmentRequest(DateTimeOffset Start, int? StaffId);

public record AppointmentResponse(
    int Id,
    int CustomerId,
    string CustomerName,
    int StaffId,
    string StaffName,
    int ServiceId,
    string ServiceName,
    DateTimeOffset Start,
    DateTimeOffset End,
    decimal Price,
    AppointmentStatus Status,
    string? Notes);
