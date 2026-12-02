using AppointmentSystem.Api.Common;
using AppointmentSystem.Api.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AppointmentSystem.Api.Features.Staff;

[ApiController]
[Route("api/staff")]
[Produces("application/json")]
public class StaffController(StaffDirectory directory) : ControllerBase
{
    /// <summary>Lists active staff, optionally only those who offer the given service.</summary>
    [HttpGet]
    [AllowAnonymous]
    public Task<List<StaffResponse>> List([FromQuery] int? serviceId, [FromQuery] bool includeInactive, CancellationToken ct) =>
        directory.ListAsync(serviceId, includeInactive && IsAdmin, ct);

    [HttpGet("{id:int}")]
    [AllowAnonymous]
    [ProducesResponseType<StaffResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<StaffResponse> Get(int id, CancellationToken ct) => directory.GetAsync(id, IsAdmin, ct);

    /// <summary>One staff member with email and phone number (also inactive ones). Admin only.</summary>
    [HttpGet("{id:int}/details")]
    [Authorize(Roles = nameof(Role.Admin))]
    [ProducesResponseType<StaffDetailsResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<StaffDetailsResponse> GetDetails(int id, CancellationToken ct) => directory.GetDetailsAsync(id, ct);

    /// <summary>Creates a staff account (login with role Staff + staff profile). Admin only.</summary>
    [HttpPost]
    [Authorize(Roles = nameof(Role.Admin))]
    [ProducesResponseType<StaffResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<StaffResponse>> Create(CreateStaffRequest request, CancellationToken ct)
    {
        var staff = await directory.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = staff.Id }, staff);
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = nameof(Role.Admin))]
    [ProducesResponseType<StaffResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<StaffResponse> Update(int id, UpdateStaffRequest request, CancellationToken ct) =>
        directory.UpdateAsync(id, request, ct);

    /// <summary>Deactivates the staff member and their login (soft delete).</summary>
    [HttpDelete("{id:int}")]
    [Authorize(Roles = nameof(Role.Admin))]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Deactivate(int id, CancellationToken ct)
    {
        await directory.DeactivateAsync(id, ct);
        return NoContent();
    }

    /// <summary>Replaces the list of active services this staff member offers; inactive assignments are kept. Admin only.</summary>
    [HttpPut("{id:int}/services")]
    [Authorize(Roles = nameof(Role.Admin))]
    [ProducesResponseType<StaffResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<StaffResponse> SetServices(int id, SetStaffServicesRequest request, CancellationToken ct) =>
        directory.SetServicesAsync(id, request, ct);

    /// <summary>Weekly schedule, Monday first. Days not listed are days off.</summary>
    [HttpGet("{id:int}/working-hours")]
    [AllowAnonymous]
    [ProducesResponseType<List<WorkingHoursResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<List<WorkingHoursResponse>> GetWorkingHours(int id, CancellationToken ct) =>
        directory.GetWorkingHoursAsync(id, ct);

    /// <summary>Replaces the whole weekly schedule. Admin, or the staff member for their own schedule.</summary>
    [HttpPut("{id:int}/working-hours")]
    [Authorize(Roles = $"{nameof(Role.Admin)},{nameof(Role.Staff)}")]
    [ProducesResponseType<List<WorkingHoursResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<List<WorkingHoursResponse>>> SetWorkingHours(
        int id, SetWorkingHoursRequest request, CancellationToken ct)
    {
        // Staff profiles are public, so 403 (not 404) does not reveal anything new.
        if (!IsAdmin && !await directory.IsOwnProfileAsync(id, User.GetUserId(), ct))
        {
            return Problem(statusCode: StatusCodes.Status403Forbidden,
                title: "Staff members can only change their own working hours.");
        }

        return await directory.SetWorkingHoursAsync(id, request, ct);
    }

    private bool IsAdmin => User.IsInRole(nameof(Role.Admin));
}
