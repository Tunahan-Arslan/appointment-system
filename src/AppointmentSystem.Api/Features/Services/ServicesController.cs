using AppointmentSystem.Api.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AppointmentSystem.Api.Features.Services;

[ApiController]
[Route("api/services")]
[Produces("application/json")]
public class ServicesController(ServiceCatalog catalog) : ControllerBase
{
    /// <summary>Lists active services. Admins can pass includeInactive=true to see deactivated ones too.</summary>
    [HttpGet]
    [AllowAnonymous]
    public Task<List<ServiceResponse>> List([FromQuery] bool includeInactive, CancellationToken ct) =>
        catalog.ListAsync(includeInactive && IsAdmin, ct);

    /// <summary>One service. Deactivated services are visible to admins only.</summary>
    [HttpGet("{id:int}")]
    [AllowAnonymous]
    [ProducesResponseType<ServiceResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<ServiceResponse> Get(int id, CancellationToken ct) => catalog.GetAsync(id, IsAdmin, ct);

    [HttpPost]
    [Authorize(Roles = nameof(Role.Admin))]
    [ProducesResponseType<ServiceResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ServiceResponse>> Create(CreateServiceRequest request, CancellationToken ct)
    {
        var service = await catalog.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = service.Id }, service);
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = nameof(Role.Admin))]
    [ProducesResponseType<ServiceResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<ServiceResponse> Update(int id, UpdateServiceRequest request, CancellationToken ct) =>
        catalog.UpdateAsync(id, request, ct);

    /// <summary>Deactivates the service (soft delete). The row and its appointments are kept.</summary>
    [HttpDelete("{id:int}")]
    [Authorize(Roles = nameof(Role.Admin))]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Deactivate(int id, CancellationToken ct)
    {
        await catalog.DeactivateAsync(id, ct);
        return NoContent();
    }

    private bool IsAdmin => User.IsInRole(nameof(Role.Admin));
}
