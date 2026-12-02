using AppointmentSystem.Api.Common;
using AppointmentSystem.Api.Common.Errors;
using AppointmentSystem.Api.Data;
using AppointmentSystem.Api.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AppointmentSystem.Api.Features.Availability;

public record SlotResponse(DateTimeOffset Start, DateTimeOffset End);

public record AvailabilityResponse(DateOnly Date, string TimeZone, List<SlotResponse> Slots);

[ApiController]
[Route("api/availability")]
[Produces("application/json")]
public class AvailabilityController(AppDbContext db, BusinessCalendar calendar, TimeProvider timeProvider) : ControllerBase
{
    /// <summary>
    /// Free start times for one staff member, service and local date. A read-only snapshot:
    /// a slot shown here can still be taken by someone else before you book (then booking returns 409).
    /// </summary>
    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType<AvailabilityResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<AvailabilityResponse> Get(
        [FromQuery] int staffId, [FromQuery] int serviceId, [FromQuery] DateOnly date, CancellationToken ct)
    {
        var service = await db.Services.AsNoTracking()
            .SingleOrDefaultAsync(s => s.Id == serviceId && s.IsActive, ct)
            ?? throw new NotFoundException("Service not found.");

        var staff = await db.StaffMembers.AsNoTracking()
            .Include(s => s.WorkingHours)
            .SingleOrDefaultAsync(s => s.Id == staffId && s.IsActive && s.Services.Any(x => x.ServiceId == serviceId), ct)
            ?? throw new NotFoundException("Staff member not found or does not offer this service.");

        var timeZone = calendar.TimeZone;
        var dayStartUtc = TimeZoneInfo.ConvertTimeToUtc(date.ToDateTime(TimeOnly.MinValue), timeZone);
        var dayEndUtc = TimeZoneInfo.ConvertTimeToUtc(date.AddDays(1).ToDateTime(TimeOnly.MinValue), timeZone);

        var busy = await db.Appointments.AsNoTracking()
            .Where(a => a.StaffMemberId == staffId && a.Status == AppointmentStatus.Scheduled &&
                        a.StartUtc < dayEndUtc && a.EndUtc > dayStartUtc)
            .Select(a => new TimeRange(a.StartUtc, a.EndUtc))
            .ToListAsync(ct);

        var week = staff.WorkingHours.ToDictionary(w => w.DayOfWeek, w => new ShiftHours(w.StartTime, w.EndTime));
        var slots = SlotCalculator.GetFreeSlots(
            date, week, service.DurationMinutes, calendar.SlotIntervalMinutes, busy,
            timeProvider.GetUtcNow().UtcDateTime, timeZone);

        return new AvailabilityResponse(date, calendar.IanaTimeZoneId,
            slots.Select(s => new SlotResponse(calendar.ToLocal(s.StartUtc), calendar.ToLocal(s.EndUtc))).ToList());
    }
}
