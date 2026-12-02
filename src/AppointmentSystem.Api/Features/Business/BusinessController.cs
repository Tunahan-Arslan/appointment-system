using AppointmentSystem.Api.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AppointmentSystem.Api.Features.Business;

/// <summary>Business-wide settings that clients need, e.g. to show times in the business time zone.</summary>
public record BusinessInfoResponse(string TimeZone, int SlotIntervalMinutes);

[ApiController]
[Route("api/business")]
[Produces("application/json")]
public class BusinessController(BusinessCalendar calendar) : ControllerBase
{
    /// <summary>The business time zone (IANA id) and the slot interval. Configured in appsettings "Business".</summary>
    [HttpGet]
    [AllowAnonymous]
    public BusinessInfoResponse Get() => new(calendar.IanaTimeZoneId, calendar.SlotIntervalMinutes);
}
