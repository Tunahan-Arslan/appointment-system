using AppointmentSystem.Api.Common;
using AppointmentSystem.Api.Common.Errors;
using AppointmentSystem.Api.Data;
using AppointmentSystem.Api.Domain;
using AppointmentSystem.Api.Features.Availability;
using AppointmentSystem.Api.Notifications;
using Microsoft.EntityFrameworkCore;

namespace AppointmentSystem.Api.Features.Appointments;

/// <summary>
/// Booking, cancelling and rescheduling. Create and reschedule share one code path
/// (<see cref="EnsureBookableAsync"/>) that runs while the customer and staff rows are locked.
/// Each command notifies the customer only after its transaction is committed and the locks are released (D-52).
/// </summary>
public class AppointmentService(
    AppDbContext db, BusinessCalendar calendar, TimeProvider timeProvider, AppointmentNotifier notifier)
{
    private DateTime NowUtc => timeProvider.GetUtcNow().UtcDateTime;

    // ---------- Queries ----------

    public async Task<List<AppointmentResponse>> ListAsync(
        Caller caller, DateTimeOffset? from, DateTimeOffset? to, int? staffId, CancellationToken ct)
    {
        var query = VisibleTo(caller);
        if (from is not null)
        {
            var fromUtc = from.Value.UtcDateTime;
            query = query.Where(a => a.EndUtc > fromUtc);
        }

        if (to is not null)
        {
            var toUtc = to.Value.UtcDateTime;
            query = query.Where(a => a.StartUtc < toUtc);
        }

        if (staffId is not null)
        {
            query = query.Where(a => a.StaffMemberId == staffId);
        }

        var rows = await Project(query.OrderBy(a => a.StartUtc)).ToListAsync(ct);
        return rows.Select(ToResponse).ToList();
    }

    /// <summary>True if the appointment exists and the caller may see it (same rules as <see cref="GetAsync"/>).</summary>
    public Task<bool> IsVisibleAsync(Caller caller, int id, CancellationToken ct) =>
        VisibleTo(caller).AnyAsync(a => a.Id == id, ct);

    /// <summary>404 if the appointment does not exist or the caller may not see it (D-15).</summary>
    public async Task<AppointmentResponse> GetAsync(Caller caller, int id, CancellationToken ct)
    {
        var row = await Project(VisibleTo(caller).Where(a => a.Id == id)).SingleOrDefaultAsync(ct)
            ?? throw NotFound(id);
        return ToResponse(row);
    }

    // ---------- Commands ----------

    public async Task<AppointmentResponse> BookAsync(Caller caller, BookAppointmentRequest request, CancellationToken ct)
    {
        var customerId = await ResolveCustomerAsync(caller, request.CustomerId, ct);

        // Inactive services cannot be booked (existing appointments of an inactive service stay valid, D-30).
        var service = await db.Services.AsNoTracking()
            .SingleOrDefaultAsync(s => s.Id == request.ServiceId && s.IsActive, ct)
            ?? throw new BusinessRuleException("Unknown or inactive service.");

        var startUtc = request.Start.UtcDateTime;
        var range = new TimeRange(startUtc, startUtc.AddMinutes(service.DurationMinutes));

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await LockRowsAsync(customerId, request.StaffId, ct);
        await EnsureBookableAsync(request.StaffId, service.Id, range, customerId, excludeAppointmentId: null, ct);

        var appointment = new Appointment
        {
            CustomerId = customerId,
            StaffMemberId = request.StaffId,
            ServiceId = service.Id,
            StartUtc = range.StartUtc,
            EndUtc = range.EndUtc,     // snapshot of the duration (D-18)
            Price = service.Price,     // snapshot of the price (D-18)
            Notes = request.Notes?.Trim(),
            CreatedAtUtc = NowUtc,
        };
        db.Appointments.Add(appointment);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct); // releases the row locks

        var booked = await GetAsync(caller, appointment.Id, ct);
        await notifier.NotifyAsync(AppointmentNotificationKind.Booked, booked, previousStart: null, ct);
        return booked;
    }

    /// <summary>
    /// Same validation and locks as booking (D-12). The moved appointment keeps its duration and price,
    /// and is excluded from the overlap check so it does not conflict with itself.
    /// </summary>
    public async Task<AppointmentResponse> RescheduleAsync(
        Caller caller, int id, RescheduleAppointmentRequest request, CancellationToken ct)
    {
        var appointment = await VisibleTo(caller).SingleOrDefaultAsync(a => a.Id == id, ct) ?? throw NotFound(id);
        EnsureChangeable(appointment);

        var previousStart = calendar.ToLocal(appointment.StartUtc);
        var targetStaffId = request.StaffId ?? appointment.StaffMemberId;
        var startUtc = request.Start.UtcDateTime;
        var range = new TimeRange(startUtc, startUtc + (appointment.EndUtc - appointment.StartUtc));

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await LockRowsAsync(appointment.CustomerId, targetStaffId, ct);
        await EnsureBookableAsync(targetStaffId, appointment.ServiceId, range, appointment.CustomerId, appointment.Id, ct);

        appointment.StaffMemberId = targetStaffId;
        appointment.StartUtc = range.StartUtc;
        appointment.EndUtc = range.EndUtc;
        await SaveWithConcurrencyCheckAsync(ct);
        await transaction.CommitAsync(ct); // releases the row locks

        var moved = await GetAsync(caller, id, ct);
        await notifier.NotifyAsync(AppointmentNotificationKind.Rescheduled, moved, previousStart, ct);
        return moved;
    }

    /// <summary>
    /// No row locks: freeing a slot can never create a double booking. The appointment's rowversion
    /// still detects a parallel cancel or reschedule of the same appointment (409).
    /// </summary>
    public async Task<AppointmentResponse> CancelAsync(Caller caller, int id, CancellationToken ct)
    {
        var appointment = await VisibleTo(caller).SingleOrDefaultAsync(a => a.Id == id, ct) ?? throw NotFound(id);
        EnsureChangeable(appointment);

        appointment.Status = AppointmentStatus.Cancelled;
        appointment.CancelledAtUtc = NowUtc;
        await SaveWithConcurrencyCheckAsync(ct); // its own implicit transaction, committed here

        var cancelled = await GetAsync(caller, id, ct);
        await notifier.NotifyAsync(AppointmentNotificationKind.Cancelled, cancelled, previousStart: null, ct);
        return cancelled;
    }

    // ---------- Rules ----------

    /// <summary>
    /// Locks the customer row and then the staff row (fixed order, D-13), until the transaction ends.
    /// Every other request that wants to book for the same staff member or customer waits here.
    /// </summary>
    private async Task LockRowsAsync(int customerId, int staffId, CancellationToken ct)
    {
        await db.LockUserAsync(customerId, ct);
        if (!await db.LockStaffAsync(staffId, ct))
        {
            throw new BusinessRuleException("Staff member not found or inactive.");
        }
    }

    /// <summary>
    /// All checks are made AFTER the locks are taken, so they see the latest committed data:
    /// staff state, working hours and existing appointments cannot change until we commit.
    /// </summary>
    private async Task EnsureBookableAsync(
        int staffId, int serviceId, TimeRange range, int customerId, int? excludeAppointmentId, CancellationToken ct)
    {
        var staff = await db.StaffMembers.AsNoTracking()
            .Include(s => s.WorkingHours)
            .Include(s => s.Services)
            .SingleOrDefaultAsync(s => s.Id == staffId, ct);

        if (staff is null || !staff.IsActive)
        {
            throw new BusinessRuleException("Staff member not found or inactive.");
        }

        if (staff.Services.All(x => x.ServiceId != serviceId))
        {
            throw new BusinessRuleException("This staff member does not offer the selected service.");
        }

        var week = staff.WorkingHours.ToDictionary(w => w.DayOfWeek, w => new ShiftHours(w.StartTime, w.EndTime));
        var timeError = SlotCalculator.CheckBookingTime(range, week, calendar.SlotIntervalMinutes, NowUtc, calendar.TimeZone);
        if (timeError is not null)
        {
            throw new BusinessRuleException("Invalid appointment time.", timeError);
        }

        var excludeId = excludeAppointmentId ?? 0;
        var scheduled = db.Appointments.Where(a =>
            a.Status == AppointmentStatus.Scheduled &&
            a.Id != excludeId &&
            a.StartUtc < range.EndUtc && range.StartUtc < a.EndUtc); // half-open overlap (D-14)

        if (await scheduled.AnyAsync(a => a.StaffMemberId == staffId, ct))
        {
            throw new ConflictException("This time slot is no longer available.");
        }

        if (await scheduled.AnyAsync(a => a.CustomerId == customerId, ct))
        {
            throw new ConflictException("The customer already has an appointment at this time.");
        }
    }

    private void EnsureChangeable(Appointment appointment)
    {
        if (appointment.Status != AppointmentStatus.Scheduled)
        {
            throw new ConflictException("Only scheduled appointments can be changed.", "The appointment is cancelled.");
        }

        if (appointment.StartUtc <= NowUtc)
        {
            throw new BusinessRuleException("Appointments that have already started cannot be changed.");
        }
    }

    /// <summary>Customers book for themselves; admins must say for which active customer.</summary>
    private async Task<int> ResolveCustomerAsync(Caller caller, int? requestedCustomerId, CancellationToken ct)
    {
        if (!caller.IsAdmin)
        {
            return caller.UserId; // a customerId in the body is ignored for customers
        }

        if (requestedCustomerId is null)
        {
            throw new BusinessRuleException("customerId is required when an admin books an appointment.");
        }

        var isActiveCustomer = await db.Users.AnyAsync(
            u => u.Id == requestedCustomerId && u.Role == Role.Customer && u.IsActive, ct);
        return isActiveCustomer
            ? requestedCustomerId.Value
            : throw new BusinessRuleException("customerId must belong to an active customer.");
    }

    private async Task SaveWithConcurrencyCheckAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            // The rowversion changed since we read the appointment: someone else cancelled or moved it.
            throw new ConflictException("The appointment was changed by another request. Please reload it.");
        }
    }

    // ---------- Visibility and mapping ----------

    /// <summary>Ownership filter from the token (D-15): customers see their own, staff their assigned, admins all.</summary>
    private IQueryable<Appointment> VisibleTo(Caller caller) => caller.Role switch
    {
        Role.Admin => db.Appointments,
        Role.Staff => db.Appointments.Where(a => a.StaffMember.UserId == caller.UserId),
        Role.Customer => db.Appointments.Where(a => a.CustomerId == caller.UserId),
        _ => db.Appointments.Where(_ => false),
    };

    private record Row(
        int Id, int CustomerId, string CustomerName, int StaffId, string StaffName, int ServiceId,
        string ServiceName, DateTime StartUtc, DateTime EndUtc, decimal Price, AppointmentStatus Status, string? Notes);

    private static IQueryable<Row> Project(IQueryable<Appointment> query) =>
        query.Select(a => new Row(
            a.Id, a.CustomerId, a.Customer.FullName, a.StaffMemberId, a.StaffMember.User.FullName,
            a.ServiceId, a.Service.Name, a.StartUtc, a.EndUtc, a.Price, a.Status, a.Notes));

    private AppointmentResponse ToResponse(Row r) => new(
        r.Id, r.CustomerId, r.CustomerName, r.StaffId, r.StaffName, r.ServiceId, r.ServiceName,
        calendar.ToLocal(r.StartUtc), calendar.ToLocal(r.EndUtc), r.Price, r.Status, r.Notes);

    private static NotFoundException NotFound(int id) => new("Appointment not found.", $"No appointment with id {id}.");
}
