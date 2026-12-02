using AppointmentSystem.Api.Data;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace AppointmentSystem.Api.Common;

/// <summary>
/// Healthy when the database answers. Used by <c>GET /api/health</c> (Docker / CI smoke test, D-51).
/// Built-in health checks plus these few lines instead of an extra NuGet package.
/// </summary>
public class DatabaseHealthCheck(AppDbContext db) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct = default) =>
        await db.Database.CanConnectAsync(ct)
            ? HealthCheckResult.Healthy()
            : HealthCheckResult.Unhealthy("Database is not reachable.");
}
