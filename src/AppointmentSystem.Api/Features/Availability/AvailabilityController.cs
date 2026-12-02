using AppointmentSystem.Api.Common;
using AppointmentSystem.Api.Common.Errors;
using AppointmentSystem.Api.Data;
using AppointmentSystem.Api.Domain;
using AppointmentSystem.Api.Features.Appointments;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AppointmentSystem.Api.Features.Availability;

public record SlotResponse(DateTimeOffset Start, DateTimeOffset End);

/// <summary>The staff member's shift on that date, in local business time.</summary>
public record ShiftResponse(TimeOnly Start, TimeOnly End);

/// <summary>
/// Shift is null when the staff member does not work on that date, so clients can tell
/// "day off" apart from "fully booked" (both have no slots).
/// </summary>
public record AvailabilityResponse(DateOnly Date, string TimeZone, ShiftResponse? Shift, List<SlotResponse> Slots);

[ApiController]
[Route("api/availability")]
[Produces("application/json")]
public class AvailabilityController(
    AppDbContext db, BusinessCalendar calendar, TimeProvider timeProvider, AppointmentService appointments) : ControllerBase
{
    /// <summary>
    /// Free start times for one staff member, service and local date. A read-only snapshot:
    /// a slot shown here can still be taken by someone else before you book (then booking returns 409).
    /// </summary>
    /// <param name="excludeAppointmentId">
    /// For rescheduling: this appointment does not count as busy, so it can be moved by less than its own
    /// length (10:00 â†’ 10:15). Only honoured for a logged-in caller who can see the appointment; otherwise
    /// ignored, so it reveals nothing about other people's appointments.
    /// </param>
    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType<AvailabilityResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<AvailabilityResponse> Get(
        [FromQuery] int staffId, [FromQuery] int serviceId, [FromQuery] DateOnly date,
        [FromQuery] int? excludeAppointmentId, CancellationToken ct)
    {
        var service = await db.Services.AsNoTracking()
            .SingleOrDefaultAsync(s => s.Id == serviceId && s.IsActive, ct)
            ?? throw new NotFoundException("Service not found.");

        var staff = await db.StaffMembers.AsNoTracking()
            .Include(s => s.WorkingHours)
            .SingleOrDefaultAsync(s => s.Id == staffId && s.IsActive && s.Services.Any(x => x.ServiceId == serviceId), ct)
            ?? throw new NotFoundException("Staff member not found or does not offer this service.");

        var excludedId = excludeAppointmentId is int id && User.Identity?.IsAuthenticated == true &&
                         await appointments.IsVisibleAsync(User.ToCaller(), id, ct)
            ? id
            : 0; // identity ids start at 1, so 0 excludes nothing

        var timeZone = calendar.TimeZone;
        var dayStartUtc = TimeZoneInfo.ConvertTimeToUtc(date.ToDateTime(TimeOnly.MinValue), timeZone);
        var dayEndUtc = TimeZoneInfo.ConvertTimeToUtc(date.AddDays(1).ToDateTime(TimeOnly.MinValue), timeZone);

        var busy = await db.Appointments.AsNoTracking()
            .Where(a => a.StaffMemberId == staffId && a.Status == AppointmentStatus.Scheduled && a.Id != excludedId &&
                        a.StartUtc < dayEndUtc && a.EndUtc > dayStartUtc)
            .Select(a => new TimeRange(a.StartUtc, a.EndUtc))
            .ToListAsync(ct);

        var week = staff.WorkingHours.ToDictionary(w => w.DayOfWeek, w => new ShiftHours(w.StartTime, w.EndTime));
        var slots = SlotCalculator.GetFreeSlots(
            date, week, service.DurationMinutes, calendar.SlotIntervalMinutes, busy,
            timeProvider.GetUtcNow().UtcDateTime, timeZone);

        var shift = week.TryGetValue(date.DayOfWeek, out var hours) ? new ShiftResponse(hours.Start, hours.End) : null;
        return new AvailabilityResponse(date, calendar.IanaTimeZoneId, shift,
            slots.Select(s => new SlotResponse(calendar.ToLocal(s.StartUtc), calendar.ToLocal(s.EndUtc))).ToList());
    }
}
