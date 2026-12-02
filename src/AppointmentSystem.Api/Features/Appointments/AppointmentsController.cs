using AppointmentSystem.Api.Common;
using AppointmentSystem.Api.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AppointmentSystem.Api.Features.Appointments;

[ApiController]
[Route("api/appointments")]
[Produces("application/json")]
[Authorize]
public class AppointmentsController(AppointmentService appointments) : ControllerBase
{
    /// <summary>Customers see their own, staff their assigned, admins all appointments.</summary>
    [HttpGet]
    public Task<List<AppointmentResponse>> List(
        [FromQuery] DateTimeOffset? from, [FromQuery] DateTimeOffset? to, [FromQuery] int? staffId, CancellationToken ct) =>
        appointments.ListAsync(User.ToCaller(), from, to, staffId, ct);

    [HttpGet("{id:int}")]
    [ProducesResponseType<AppointmentResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<AppointmentResponse> Get(int id, CancellationToken ct) =>
        appointments.GetAsync(User.ToCaller(), id, ct);

    /// <summary>Books an appointment. 409 if the slot was taken in the meantime.</summary>
    [HttpPost]
    [Authorize(Roles = $"{nameof(Role.Customer)},{nameof(Role.Admin)}")]
    [ProducesResponseType<AppointmentResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<AppointmentResponse>> Book(BookAppointmentRequest request, CancellationToken ct)
    {
        var appointment = await appointments.BookAsync(User.ToCaller(), request, ct);
        return CreatedAtAction(nameof(Get), new { id = appointment.Id }, appointment);
    }

    [HttpPost("{id:int}/cancel")]
    [ProducesResponseType<AppointmentResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<AppointmentResponse> Cancel(int id, CancellationToken ct) =>
        appointments.CancelAsync(User.ToCaller(), id, ct);

    /// <summary>Moves the appointment to a new start time and optionally to another staff member.</summary>
    [HttpPost("{id:int}/reschedule")]
    [Authorize(Roles = $"{nameof(Role.Customer)},{nameof(Role.Admin)}")]
    [ProducesResponseType<AppointmentResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public Task<AppointmentResponse> Reschedule(int id, RescheduleAppointmentRequest request, CancellationToken ct) =>
        appointments.RescheduleAsync(User.ToCaller(), id, request, ct);
}
