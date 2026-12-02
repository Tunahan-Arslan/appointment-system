using AppointmentSystem.Api.Common;
using AppointmentSystem.Api.Common.Errors;
using AppointmentSystem.Api.Data;
using AppointmentSystem.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace AppointmentSystem.Api.Features.Services;

/// <summary>
/// Business logic for services (what the business sells). Named "catalog" to avoid
/// the confusing name "ServiceService".
/// </summary>
public class ServiceCatalog(AppDbContext db)
{
    public async Task<List<ServiceResponse>> ListAsync(bool includeInactive, CancellationToken ct) =>
        await db.Services.AsNoTracking()
            .Where(s => includeInactive || s.IsActive)
            .OrderBy(s => s.Name)
            .Select(s => new ServiceResponse(s.Id, s.Name, s.Description, s.DurationMinutes, s.Price, s.IsActive))
            .ToListAsync(ct);

    public async Task<ServiceResponse> GetAsync(int id, bool includeInactive, CancellationToken ct)
    {
        var service = await db.Services.AsNoTracking()
            .SingleOrDefaultAsync(s => s.Id == id && (includeInactive || s.IsActive), ct);
        return service is null ? throw NotFound(id) : ServiceResponse.From(service);
    }

    public async Task<ServiceResponse> CreateAsync(CreateServiceRequest request, CancellationToken ct)
    {
        EnsureValidDuration(request.DurationMinutes);
        var name = request.Name.Trim();
        await EnsureNameIsFreeAsync(name, exceptId: null, ct);

        var service = new Service
        {
            Name = name,
            Description = request.Description?.Trim(),
            DurationMinutes = request.DurationMinutes,
            Price = request.Price,
        };
        db.Services.Add(service);
        await SaveAsync(name, ct);

        return ServiceResponse.From(service);
    }

    /// <summary>
    /// Existing appointments are not affected: they keep the duration and price copied at booking time.
    /// </summary>
    public async Task<ServiceResponse> UpdateAsync(int id, UpdateServiceRequest request, CancellationToken ct)
    {
        EnsureValidDuration(request.DurationMinutes);
        var service = await db.Services.SingleOrDefaultAsync(s => s.Id == id, ct) ?? throw NotFound(id);
        var name = request.Name.Trim();
        await EnsureNameIsFreeAsync(name, exceptId: id, ct);

        service.Name = name;
        service.Description = request.Description?.Trim();
        service.DurationMinutes = request.DurationMinutes;
        service.Price = request.Price;
        service.IsActive = request.IsActive;
        await SaveAsync(name, ct);

        return ServiceResponse.From(service);
    }

    /// <summary>
    /// Soft delete: the row stays because appointments reference it. Idempotent.
    /// An inactive service is hidden from customers and cannot be booked or assigned to staff.
    /// </summary>
    public async Task DeactivateAsync(int id, CancellationToken ct)
    {
        var updated = await db.Services.Where(s => s.Id == id)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.IsActive, false), ct);
        if (updated == 0)
        {
            throw NotFound(id);
        }
    }

    private static void EnsureValidDuration(int minutes)
    {
        if (minutes % ServiceRules.DurationStep != 0)
        {
            throw new BusinessRuleException(
                "Invalid duration.", $"DurationMinutes must be a multiple of {ServiceRules.DurationStep}.");
        }
    }

    private async Task EnsureNameIsFreeAsync(string name, int? exceptId, CancellationToken ct)
    {
        // The database collation is case-insensitive, so "haircut" and "Haircut" are the same name.
        if (await db.Services.AnyAsync(s => s.Name == name && s.Id != exceptId, ct))
        {
            throw DuplicateName(name);
        }
    }

    private async Task SaveAsync(string name, CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            throw DuplicateName(name); // Two admins created the same name at the same moment.
        }
    }

    private static NotFoundException NotFound(int id) => new("Service not found.", $"No service with id {id}.");

    private static ConflictException DuplicateName(string name) =>
        new("Service name already exists.", $"A service named '{name}' already exists.");
}
