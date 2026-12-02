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

    /// <summary>What the API believes about the caller after the forwarded-headers middleware.</summary>
    [HttpGet("client")]
    [AllowAnonymous]
    public ClientInfo Client() => new(HttpContext.Connection.RemoteIpAddress?.ToString(), Request.Scheme);

    public record ClientInfo(string? Ip, string Scheme);

    /// <summary>No attribute at all: protected by the fallback policy.</summary>
    [HttpGet("no-attribute")]
    public IActionResult NoAttribute() => Ok();
}
