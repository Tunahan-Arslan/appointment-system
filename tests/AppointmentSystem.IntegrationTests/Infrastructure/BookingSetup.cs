using System.Net.Http.Json;
using AppointmentSystem.Api.Features.Appointments;
using AppointmentSystem.Api.Features.Services;
using AppointmentSystem.Api.Features.Staff;

namespace AppointmentSystem.IntegrationTests.Infrastructure;

/// <summary>
/// A staff member working every day 09:00–18:00 who offers one 30-minute service.
/// Each test builds its own, so tests never compete for the same calendar.
/// </summary>
public record BookingSetup(HttpClient Admin, StaffResponse Staff, ServiceResponse Service)
{
    public static readonly TimeZoneInfo Istanbul = TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul");

    public static async Task<BookingSetup> CreateAsync(ApiFactory factory, int durationMinutes = 30)
    {
        var admin = await factory.CreateAdminClientAsync();
        var service = await admin.CreateServiceAsync(durationMinutes, price: 400m);
        var staff = await admin.AddStaffWithServiceAsync(service.Id);
        return new BookingSetup(admin, staff, service);
    }

    /// <summary>Local business time, <paramref name="daysAhead"/> days from today, with its +03:00 offset.</summary>
    public static DateTimeOffset At(int hour, int minute, int daysAhead = 7)
    {
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, Istanbul).DateTime);
        var local = today.AddDays(daysAhead).ToDateTime(new TimeOnly(hour, minute));
        return new DateTimeOffset(local, Istanbul.GetUtcOffset(local));
    }

    public Task<HttpResponseMessage> BookAsync(HttpClient customer, DateTimeOffset start, int? staffId = null) =>
        customer.PostAsJsonAsync("/api/appointments",
            new BookAppointmentRequest(staffId ?? Staff.Id, Service.Id, start, Notes: null, CustomerId: null), TestData.Json);
}

public static class BookingSetupExtensions
{
    public static async Task<StaffResponse> AddStaffWithServiceAsync(this HttpClient admin, int serviceId)
    {
        var (staff, _) = await admin.CreateStaffAsync();
        (await admin.PutAsJsonAsync($"/api/staff/{staff.Id}/services", new SetStaffServicesRequest([serviceId])))
            .EnsureSuccessStatusCode();
        var everyDay = Enum.GetValues<DayOfWeek>()
            .Select(d => new WorkingDayRequest(d, new TimeOnly(9, 0), new TimeOnly(18, 0)))
            .ToList();
        (await admin.PutAsJsonAsync($"/api/staff/{staff.Id}/working-hours", new SetWorkingHoursRequest(everyDay), TestData.Json))
            .EnsureSuccessStatusCode();
        return staff;
    }

    public static Task<HttpResponseMessage> CancelAsync(this HttpClient client, int appointmentId) =>
        client.PostAsync($"/api/appointments/{appointmentId}/cancel", content: null);

    public static Task<HttpResponseMessage> RescheduleAsync(
        this HttpClient client, int appointmentId, DateTimeOffset start, int? staffId = null) =>
        client.PostAsJsonAsync($"/api/appointments/{appointmentId}/reschedule",
            new RescheduleAppointmentRequest(start, staffId), TestData.Json);
}
