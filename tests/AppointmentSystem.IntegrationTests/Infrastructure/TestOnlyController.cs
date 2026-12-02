using AppointmentSystem.Api.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AppointmentSystem.IntegrationTests.Infrastructure;

/// <summary>
/// Exists only in the test assembly, to test role-based authorization before the real
/// admin endpoints exist. It is never part of the production API.
/// </summary>
[ApiController]
[Route("test")]
public class TestOnlyController : ControllerBase
{
    [HttpGet("admin-only")]
    [Authorize(Roles = nameof(Role.Admin))]
    public IActionResult AdminOnly() => Ok();

    [HttpGet("staff-or-admin")]
    [Authorize(Roles = $"{nameof(Role.Staff)},{nameof(Role.Admin)}")]
    public IActionResult StaffOrAdmin() => Ok();

    /// <summary>No attribute at all: protected by the fallback policy.</summary>
    [HttpGet("no-attribute")]
    public IActionResult NoAttribute() => Ok();
}
