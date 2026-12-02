using System.ComponentModel.DataAnnotations;
using AppointmentSystem.Api.Domain;

namespace AppointmentSystem.Api.Features.Services;

public record ServiceResponse(
    int Id, string Name, string? Description, int DurationMinutes, decimal Price, bool IsActive)
{
    public static ServiceResponse From(Service s) =>
        new(s.Id, s.Name, s.Description, s.DurationMinutes, s.Price, s.IsActive);
}

public record CreateServiceRequest(
    [Required, StringLength(100, MinimumLength = 2)] string Name,
    [StringLength(500)] string? Description,
    [Range(ServiceRules.MinDuration, ServiceRules.MaxDuration)] int DurationMinutes,
    [Range(0, ServiceRules.MaxPrice)] decimal Price);

/// <summary>Full update. Setting IsActive back to true reactivates a deactivated service.</summary>
public record UpdateServiceRequest(
    [Required, StringLength(100, MinimumLength = 2)] string Name,
    [StringLength(500)] string? Description,
    [Range(ServiceRules.MinDuration, ServiceRules.MaxDuration)] int DurationMinutes,
    [Range(0, ServiceRules.MaxPrice)] decimal Price,
    bool IsActive);

public static class ServiceRules
{
    public const int MinDuration = 5;
    public const int MaxDuration = 8 * 60;
    public const int DurationStep = 5;
    public const double MaxPrice = 1_000_000;
}
