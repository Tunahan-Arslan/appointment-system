using AppointmentSystem.Api.Common;
using AppointmentSystem.Api.Common.Errors;
using AppointmentSystem.Api.Data;
using AppointmentSystem.Api.Domain;
using AppointmentSystem.Api.Features.Auth;
using AppointmentSystem.Api.Features.Availability;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace AppointmentSystem.Api.Features.Staff;

/// <summary>Business logic for staff members, the services they offer and their working hours.</summary>
public class StaffDirectory(
    AppDbContext db, IPasswordHasher<User> passwordHasher, TimeProvider timeProvider, BusinessCalendar calendar)
{
    // ---------- Staff ----------

    public async Task<List<StaffResponse>> ListAsync(int? serviceId, bool includeInactive, CancellationToken ct)
    {
        var query = db.StaffMembers.AsNoTracking().Where(s => includeInactive || s.IsActive);
        if (serviceId is not null)
        {
            query = query.Where(s => s.Services.Any(x => x.ServiceId == serviceId && x.Service.IsActive));
        }

        return await query
            .OrderBy(s => s.User.FullName)
            .Select(ToResponse)
            .ToListAsync(ct);
    }

    public async Task<StaffResponse> GetAsync(int id, bool includeInactive, CancellationToken ct) =>
        await db.StaffMembers.AsNoTracking()
            .Where(s => s.Id == id && (includeInactive || s.IsActive))
            .Select(ToResponse)
            .SingleOrDefaultAsync(ct)
        ?? throw NotFound(id);

    /// <summary>Admin only: includes email and phone number, which the public endpoints leave out.</summary>
    public async Task<StaffDetailsResponse> GetDetailsAsync(int id, CancellationToken ct) =>
        await db.StaffMembers.AsNoTracking()
            .Where(s => s.Id == id)
            .Select(s => new StaffDetailsResponse(
                s.Id,
                s.User.FullName,
                s.User.Email,
                s.User.PhoneNumber,
                s.Title,
                s.IsActive,
                s.Services
                    .Where(x => x.Service.IsActive)
                    .OrderBy(x => x.Service.Name)
                    .Select(x => new StaffServiceItem(x.Service.Id, x.Service.Name))
                    .ToList(),
                s.Services
                    .Where(x => !x.Service.IsActive)
                    .OrderBy(x => x.Service.Name)
                    .Select(x => new StaffServiceItem(x.Service.Id, x.Service.Name))
                    .ToList()))
            .SingleOrDefaultAsync(ct)
        ?? throw NotFound(id);

    /// <summary>Creates the login (role Staff) and the staff profile in one SaveChanges, i.e. one transaction.</summary>
    public async Task<StaffResponse> CreateAsync(CreateStaffRequest request, CancellationToken ct)
    {
        var email = PasswordRules.NormalizeEmail(request.Email);
        if (await db.Users.AnyAsync(u => u.Email == email, ct))
        {
            throw EmailTaken();
        }

        var user = new User
        {
            FullName = request.FullName.Trim(),
            Email = email,
            PhoneNumber = request.PhoneNumber,
            PasswordHash = "",
            Role = Role.Staff,
            CreatedAtUtc = timeProvider.GetUtcNow().UtcDateTime,
        };
        user.PasswordHash = passwordHasher.HashPassword(user, request.Password);
        var staff = new StaffMember { User = user, Title = request.Title?.Trim() };
        db.StaffMembers.Add(staff);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            throw EmailTaken();
        }

        return await GetAsync(staff.Id, includeInactive: true, ct);
    }

    /// <summary>Setting IsActive to false runs the same check as <see cref="DeactivateAsync"/>.</summary>
    public async Task<StaffResponse> UpdateAsync(int id, UpdateStaffRequest request, CancellationToken ct)
    {
        await using (var transaction = await db.Database.BeginTransactionAsync(ct))
        {
            var staff = await LockAndLoadAsync(id, ct);
            if (staff.IsActive && !request.IsActive)
            {
                await EnsureNoUpcomingAppointmentsAsync(id, ct);
            }

            staff.User.FullName = request.FullName.Trim();
            staff.User.PhoneNumber = request.PhoneNumber;
            staff.Title = request.Title?.Trim();
            SetActive(staff, request.IsActive);
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }

        return await GetAsync(id, includeInactive: true, ct);
    }

    /// <summary>
    /// Soft delete. The staff member disappears from public lists, cannot be booked and cannot log in.
    /// Rows, working hours and appointment history are kept. Idempotent.
    /// Refused (409) while the staff member has upcoming scheduled appointments (D-30).
    /// </summary>
    public async Task DeactivateAsync(int id, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var staff = await LockAndLoadAsync(id, ct);
        if (staff.IsActive)
        {
            await EnsureNoUpcomingAppointmentsAsync(id, ct);
        }

        SetActive(staff, false);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }

    /// <summary>
    /// Takes the same staff row lock as booking (see RowLocks). While we hold it, no booking for this
    /// staff member can run its checks, so "check, then change" cannot be interleaved with a new appointment.
    /// </summary>
    private async Task<StaffMember> LockAndLoadAsync(int id, CancellationToken ct)
    {
        if (!await db.LockStaffAsync(id, ct))
        {
            throw NotFound(id);
        }

        return await db.StaffMembers.Include(s => s.User).SingleAsync(s => s.Id == id, ct);
    }

    private async Task EnsureNoUpcomingAppointmentsAsync(int staffId, CancellationToken ct)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var count = await UpcomingAppointments(staffId, now).CountAsync(ct);
        if (count > 0)
        {
            throw new ConflictException(
                "Staff member has upcoming appointments.",
                $"{count} scheduled appointment(s) have not ended yet. Cancel or reschedule them before deactivating.");
        }
    }

    /// <summary>Scheduled appointments that have not ended yet (an ongoing one counts too).</summary>
    private IQueryable<Appointment> UpcomingAppointments(int staffId, DateTime nowUtc) =>
        db.Appointments.Where(a =>
            a.StaffMemberId == staffId && a.Status == AppointmentStatus.Scheduled && a.EndUtc > nowUtc);

    // ---------- Services offered ----------

    /// <summary>
    /// Replaces the set of <b>active</b> services this staff member offers. Assignments to inactive services are
    /// left untouched (D-47): no response lists them as offered, so a client cannot send them back, and without
    /// this rule every save would silently delete them. They are offered again when the service is reactivated.
    /// </summary>
    public async Task<StaffResponse> SetServicesAsync(int id, SetStaffServicesRequest request, CancellationToken ct)
    {
        var staff = await db.StaffMembers
                .Include(s => s.Services).ThenInclude(x => x.Service)
                .SingleOrDefaultAsync(s => s.Id == id, ct)
            ?? throw NotFound(id);

        var wanted = request.ServiceIds.Distinct().ToList();
        var activeIds = await db.Services
            .Where(s => wanted.Contains(s.Id) && s.IsActive)
            .Select(s => s.Id)
            .ToListAsync(ct);
        // An inactive service may be sent only if it is already assigned (it is kept anyway).
        var assignedIds = staff.Services.Select(x => x.ServiceId).ToHashSet();
        var invalid = wanted.Where(w => !activeIds.Contains(w) && !assignedIds.Contains(w)).ToList();
        if (invalid.Count > 0)
        {
            throw new BusinessRuleException(
                "Unknown or inactive service.",
                $"These service ids do not exist or are inactive: {string.Join(", ", invalid)}.");
        }

        // Replace the active set: remove active services that are no longer wanted, add what is new.
        staff.Services.RemoveAll(x => x.Service.IsActive && !wanted.Contains(x.ServiceId));
        foreach (var serviceId in wanted.Where(w => staff.Services.All(x => x.ServiceId != w)))
        {
            staff.Services.Add(new StaffMemberService { ServiceId = serviceId });
        }

        await db.SaveChangesAsync(ct);
        return await GetAsync(id, includeInactive: true, ct);
    }

    // ---------- Working hours ----------

    public async Task<List<WorkingHoursResponse>> GetWorkingHoursAsync(int staffId, CancellationToken ct)
    {
        await EnsureExistsAsync(staffId, ct);

        var rows = await db.WorkingHours.AsNoTracking()
            .Where(w => w.StaffMemberId == staffId)
            .Select(w => new WorkingHoursResponse(w.DayOfWeek, w.StartTime, w.EndTime))
            .ToListAsync(ct);

        // Monday first, Sunday last (DayOfWeek has Sunday = 0).
        return rows.OrderBy(w => ((int)w.DayOfWeek + 6) % 7).ToList();
    }

    /// <summary>
    /// Replaces the whole weekly schedule in one transaction.
    /// Refused (409) if an upcoming scheduled appointment would fall outside the new hours (D-31);
    /// the check runs under the same staff row lock as booking.
    /// </summary>
    public async Task<List<WorkingHoursResponse>> SetWorkingHoursAsync(
        int staffId, SetWorkingHoursRequest request, CancellationToken ct)
    {
        var errors = WorkingHoursValidator.Validate(request.Days);
        if (errors.Count > 0)
        {
            throw new BusinessRuleException("Invalid working hours.", string.Join(" ", errors));
        }

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if (!await db.LockStaffAsync(staffId, ct))
        {
            throw NotFound(staffId);
        }

        await EnsureAppointmentsFitAsync(staffId, request.Days, ct);

        await db.WorkingHours.Where(w => w.StaffMemberId == staffId).ExecuteDeleteAsync(ct);
        db.WorkingHours.AddRange(request.Days.Select(d => new WorkingHours
        {
            StaffMemberId = staffId,
            DayOfWeek = d.DayOfWeek,
            StartTime = d.StartTime,
            EndTime = d.EndTime,
        }));

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            // Another request replaced the same schedule at the same moment.
            throw new ConflictException("Working hours were changed by another request. Please try again.");
        }

        await transaction.CommitAsync(ct);
        return await GetWorkingHoursAsync(staffId, ct);
    }

    private async Task EnsureAppointmentsFitAsync(int staffId, List<WorkingDayRequest> days, CancellationToken ct)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var upcoming = await UpcomingAppointments(staffId, now)
            .OrderBy(a => a.StartUtc)
            .Select(a => new { a.Id, a.StartUtc, a.EndUtc })
            .ToListAsync(ct);

        var week = days.ToDictionary(d => d.DayOfWeek, d => new ShiftHours(d.StartTime, d.EndTime));
        var outside = upcoming
            .Where(a => !SlotCalculator.FitsInWorkingHours(new TimeRange(a.StartUtc, a.EndUtc), week, calendar.TimeZone))
            .ToList();

        if (outside.Count > 0)
        {
            var examples = outside.Take(10).Select(a => $"#{a.Id} {calendar.ToLocal(a.StartUtc):yyyy-MM-dd HH:mm}");
            throw new ConflictException(
                "Upcoming appointments fall outside the new working hours.",
                $"{outside.Count} appointment(s) would be outside the new schedule: {string.Join(", ", examples)}. " +
                "Reschedule or cancel them first.");
        }
    }

    /// <summary>True if the given user is the staff member with this id (staff may edit their own hours).</summary>
    public Task<bool> IsOwnProfileAsync(int staffId, int userId, CancellationToken ct) =>
        db.StaffMembers.AnyAsync(s => s.Id == staffId && s.UserId == userId, ct);

    // ---------- Helpers ----------

    private static readonly System.Linq.Expressions.Expression<Func<StaffMember, StaffResponse>> ToResponse =
        s => new StaffResponse(
            s.Id,
            s.User.FullName,
            s.Title,
            s.IsActive,
            s.Services
                .Where(x => x.Service.IsActive)
                .OrderBy(x => x.Service.Name)
                .Select(x => new StaffServiceItem(x.ServiceId, x.Service.Name))
                .ToList());

    /// <summary>The staff profile and the login are activated / deactivated together.</summary>
    private static void SetActive(StaffMember staff, bool isActive)
    {
        staff.IsActive = isActive;
        staff.User.IsActive = isActive;
    }

    private async Task EnsureExistsAsync(int staffId, CancellationToken ct)
    {
        if (!await db.StaffMembers.AnyAsync(s => s.Id == staffId, ct))
        {
            throw NotFound(staffId);
        }
    }

    private static NotFoundException NotFound(int id) => new("Staff member not found.", $"No staff member with id {id}.");

    private static ConflictException EmailTaken() => new("Email is already registered.");
}
