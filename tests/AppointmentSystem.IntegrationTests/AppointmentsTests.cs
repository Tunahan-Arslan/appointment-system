using System.Net;
using System.Net.Http.Json;
using AppointmentSystem.Api.Domain;
using AppointmentSystem.Api.Features.Appointments;
using AppointmentSystem.Api.Features.Auth;
using AppointmentSystem.Api.Features.Availability;
using AppointmentSystem.Api.Features.Services;
using AppointmentSystem.Api.Features.Staff;
using AppointmentSystem.IntegrationTests.Infrastructure;
using static AppointmentSystem.IntegrationTests.Infrastructure.BookingSetup;

namespace AppointmentSystem.IntegrationTests;

[Collection(ApiCollection.Name)]
public class AppointmentsTests(ApiFactory factory)
{
    // ---------- Booking ----------

    [Fact]
    public async Task Customer_books_appointment_with_price_and_duration_snapshot()
    {
        var setup = await CreateAsync(factory);
        var customer = await factory.CreateCustomerClientAsync();

        var response = await setup.BookAsync(customer, At(10, 0));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var appointment = await response.ReadAsAsync<AppointmentResponse>();
        Assert.Equal(At(10, 0), appointment.Start);
        Assert.Equal(At(10, 30), appointment.End);
        Assert.Equal(TimeSpan.FromHours(3), appointment.Start.Offset); // shown in business time
        Assert.Equal(400m, appointment.Price);
        Assert.Equal(AppointmentStatus.Scheduled, appointment.Status);
    }

    [Fact]
    public async Task Back_to_back_appointments_are_allowed()
    {
        var setup = await CreateAsync(factory);

        var first = await setup.BookAsync(await factory.CreateCustomerClientAsync(), At(10, 0));
        var second = await setup.BookAsync(await factory.CreateCustomerClientAsync(), At(10, 30));

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
    }

    [Fact]
    public async Task Overlapping_appointment_for_same_staff_returns_409()
    {
        var setup = await CreateAsync(factory);
        await setup.BookAsync(await factory.CreateCustomerClientAsync(), At(10, 0));

        var response = await setup.BookAsync(await factory.CreateCustomerClientAsync(), At(10, 15));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Cancelled_appointment_does_not_block_the_slot()
    {
        var setup = await CreateAsync(factory);
        var first = await factory.CreateCustomerClientAsync();
        var booked = await (await setup.BookAsync(first, At(10, 0))).ReadAsAsync<AppointmentResponse>();
        await first.CancelAsync(booked.Id);

        var response = await setup.BookAsync(await factory.CreateCustomerClientAsync(), At(10, 0));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task Same_customer_cannot_book_two_staff_at_the_same_time()
    {
        var setup = await CreateAsync(factory);
        var otherStaff = await setup.Admin.AddStaffWithServiceAsync(setup.Service.Id);
        var customer = await factory.CreateCustomerClientAsync();
        await setup.BookAsync(customer, At(10, 0));

        var response = await setup.BookAsync(customer, At(10, 15), otherStaff.Id);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Theory]
    [InlineData(10, 0, -1)]  // yesterday
    [InlineData(8, 0, 7)]    // before opening
    [InlineData(17, 45, 7)]  // would end 18:15, after closing
    [InlineData(10, 7, 7)]   // not on the 15-minute grid
    public async Task Invalid_time_returns_400(int hour, int minute, int daysAhead)
    {
        var setup = await CreateAsync(factory);

        var response = await setup.BookAsync(await factory.CreateCustomerClientAsync(), At(hour, minute, daysAhead));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Staff_who_does_not_offer_the_service_cannot_be_booked()
    {
        var setup = await CreateAsync(factory);
        var otherService = await setup.Admin.CreateServiceAsync();
        var customer = await factory.CreateCustomerClientAsync();

        var response = await customer.PostAsJsonAsync("/api/appointments",
            new BookAppointmentRequest(setup.Staff.Id, otherService.Id, At(10, 0), null, null), TestData.Json);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Inactive_service_cannot_be_booked()
    {
        var setup = await CreateAsync(factory);
        await setup.Admin.DeleteAsync($"/api/services/{setup.Service.Id}");

        var response = await setup.BookAsync(await factory.CreateCustomerClientAsync(), At(10, 0));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Staff_cannot_book_and_admin_must_name_an_active_customer()
    {
        var setup = await CreateAsync(factory);
        var (_, staffEmail) = await setup.Admin.CreateStaffAsync();
        var staffClient = await factory.CreateClient().AuthenticateAsync(staffEmail, AuthClientExtensions.DefaultPassword);
        var customerEmail = AuthClientExtensions.NewEmail();
        var register = await factory.CreateClient().RegisterAsync(customerEmail);
        var customerId = (await register.ReadAsAsync<UserResponse>()).Id;

        Assert.Equal(HttpStatusCode.Forbidden, (await setup.BookAsync(staffClient, At(10, 0))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await AdminBook(null)).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await AdminBook(customerId)).StatusCode);

        Task<HttpResponseMessage> AdminBook(int? forCustomer) => setup.Admin.PostAsJsonAsync("/api/appointments",
            new BookAppointmentRequest(setup.Staff.Id, setup.Service.Id, At(11, 0), null, forCustomer), TestData.Json);
    }

    [Fact]
    public async Task Customer_id_in_body_is_ignored_for_customers()
    {
        var setup = await CreateAsync(factory);
        var customer = await factory.CreateCustomerClientAsync();
        var me = await (await customer.GetAsync("/api/auth/me")).ReadAsAsync<UserResponse>();

        var response = await customer.PostAsJsonAsync("/api/appointments",
            new BookAppointmentRequest(setup.Staff.Id, setup.Service.Id, At(10, 0), null, CustomerId: 1), TestData.Json);

        Assert.Equal(me.Id, (await response.ReadAsAsync<AppointmentResponse>()).CustomerId);
    }

    // ---------- Snapshot ----------

    [Fact]
    public async Task Changing_the_service_does_not_change_existing_appointments()
    {
        var setup = await CreateAsync(factory);
        var customer = await factory.CreateCustomerClientAsync();
        var booked = await (await setup.BookAsync(customer, At(10, 0))).ReadAsAsync<AppointmentResponse>();

        await setup.Admin.PutAsJsonAsync($"/api/services/{setup.Service.Id}",
            new UpdateServiceRequest(setup.Service.Name, null, 90, 999m, IsActive: true));

        var after = await (await customer.GetAsync($"/api/appointments/{booked.Id}")).ReadAsAsync<AppointmentResponse>();
        Assert.Equal(At(10, 30), after.End);
        Assert.Equal(400m, after.Price);
    }

    // ---------- Reschedule ----------

    [Fact]
    public async Task Reschedule_to_free_slot_keeps_duration_and_price()
    {
        var setup = await CreateAsync(factory);
        var customer = await factory.CreateCustomerClientAsync();
        var booked = await (await setup.BookAsync(customer, At(10, 0))).ReadAsAsync<AppointmentResponse>();

        var response = await customer.RescheduleAsync(booked.Id, At(14, 0));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var moved = await response.ReadAsAsync<AppointmentResponse>();
        Assert.Equal(At(14, 0), moved.Start);
        Assert.Equal(At(14, 30), moved.End);
        Assert.Equal(400m, moved.Price);
    }

    [Fact]
    public async Task Reschedule_overlapping_only_itself_is_allowed()
    {
        var setup = await CreateAsync(factory);
        var customer = await factory.CreateCustomerClientAsync();
        var booked = await (await setup.BookAsync(customer, At(10, 0))).ReadAsAsync<AppointmentResponse>();

        var response = await customer.RescheduleAsync(booked.Id, At(10, 15));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Reschedule_onto_another_appointment_returns_409()
    {
        var setup = await CreateAsync(factory);
        await setup.BookAsync(await factory.CreateCustomerClientAsync(), At(11, 0));
        var customer = await factory.CreateCustomerClientAsync();
        var booked = await (await setup.BookAsync(customer, At(10, 0))).ReadAsAsync<AppointmentResponse>();

        var response = await customer.RescheduleAsync(booked.Id, At(11, 15));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Reschedule_to_other_staff_requires_that_staff_to_offer_the_service()
    {
        var setup = await CreateAsync(factory);
        var offering = await setup.Admin.AddStaffWithServiceAsync(setup.Service.Id);
        var otherService = await setup.Admin.CreateServiceAsync();
        var notOffering = await setup.Admin.AddStaffWithServiceAsync(otherService.Id);
        var customer = await factory.CreateCustomerClientAsync();
        var booked = await (await setup.BookAsync(customer, At(10, 0))).ReadAsAsync<AppointmentResponse>();

        var refused = await customer.RescheduleAsync(booked.Id, At(10, 0), notOffering.Id);
        var moved = await customer.RescheduleAsync(booked.Id, At(10, 0), offering.Id);

        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.Equal(HttpStatusCode.OK, moved.StatusCode);
        Assert.Equal(offering.Id, (await moved.ReadAsAsync<AppointmentResponse>()).StaffId);
    }

    [Fact]
    public async Task Cancelled_appointment_cannot_be_cancelled_or_rescheduled_again()
    {
        var setup = await CreateAsync(factory);
        var customer = await factory.CreateCustomerClientAsync();
        var booked = await (await setup.BookAsync(customer, At(10, 0))).ReadAsAsync<AppointmentResponse>();
        Assert.Equal(HttpStatusCode.OK, (await customer.CancelAsync(booked.Id)).StatusCode);

        Assert.Equal(HttpStatusCode.Conflict, (await customer.CancelAsync(booked.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await customer.RescheduleAsync(booked.Id, At(12, 0))).StatusCode);
    }

    // ---------- Ownership ----------

    [Fact]
    public async Task Customer_cannot_see_or_change_another_customers_appointment()
    {
        var setup = await CreateAsync(factory);
        var owner = await factory.CreateCustomerClientAsync();
        var other = await factory.CreateCustomerClientAsync();
        var booked = await (await setup.BookAsync(owner, At(10, 0))).ReadAsAsync<AppointmentResponse>();

        var list = await (await other.GetAsync("/api/appointments")).ReadAsAsync<List<AppointmentResponse>>();
        Assert.DoesNotContain(list, a => a.Id == booked.Id);
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"/api/appointments/{booked.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.CancelAsync(booked.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.RescheduleAsync(booked.Id, At(12, 0))).StatusCode);

        // And the owner still has it, unchanged.
        var mine = await (await owner.GetAsync($"/api/appointments/{booked.Id}")).ReadAsAsync<AppointmentResponse>();
        Assert.Equal(AppointmentStatus.Scheduled, mine.Status);
        Assert.Equal(At(10, 0), mine.Start);
    }

    [Fact]
    public async Task Staff_sees_and_cancels_only_assigned_appointments()
    {
        var admin = await factory.CreateAdminClientAsync();
        var service = await admin.CreateServiceAsync();
        var (mine, myEmail) = await admin.CreateStaffAsync();
        await admin.PutAsJsonAsync($"/api/staff/{mine.Id}/services", new SetStaffServicesRequest([service.Id]));
        await admin.PutAsJsonAsync($"/api/staff/{mine.Id}/working-hours", new SetWorkingHoursRequest(
            Enum.GetValues<DayOfWeek>().Select(d => new WorkingDayRequest(d, new TimeOnly(9, 0), new TimeOnly(18, 0))).ToList()),
            TestData.Json);
        var others = await admin.AddStaffWithServiceAsync(service.Id);
        var customer = await factory.CreateCustomerClientAsync();
        var mySetup = new BookingSetup(admin, mine, service);
        var myAppointment = await (await mySetup.BookAsync(customer, At(10, 0))).ReadAsAsync<AppointmentResponse>();
        var otherAppointment = await (await mySetup.BookAsync(customer, At(12, 0), others.Id)).ReadAsAsync<AppointmentResponse>();
        var staffClient = await factory.CreateClient().AuthenticateAsync(myEmail, AuthClientExtensions.DefaultPassword);

        var list = await (await staffClient.GetAsync("/api/appointments")).ReadAsAsync<List<AppointmentResponse>>();

        Assert.Equal([myAppointment.Id], list.Select(a => a.Id));
        Assert.Equal(HttpStatusCode.NotFound, (await staffClient.CancelAsync(otherAppointment.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await staffClient.CancelAsync(myAppointment.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await staffClient.RescheduleAsync(myAppointment.Id, At(14, 0))).StatusCode);
    }

    // ---------- Availability ----------

    [Fact]
    public async Task Availability_hides_booked_slots_and_shows_them_again_after_cancel()
    {
        var setup = await CreateAsync(factory);
        var customer = await factory.CreateCustomerClientAsync();
        var anonymous = factory.CreateClient();
        var date = DateOnly.FromDateTime(At(10, 0).DateTime);
        var url = $"/api/availability?staffId={setup.Staff.Id}&serviceId={setup.Service.Id}&date={date:yyyy-MM-dd}";

        var before = await (await anonymous.GetAsync(url)).ReadAsAsync<AvailabilityResponse>();
        var booked = await (await setup.BookAsync(customer, At(10, 0))).ReadAsAsync<AppointmentResponse>();
        var during = await (await anonymous.GetAsync(url)).ReadAsAsync<AvailabilityResponse>();
        await customer.CancelAsync(booked.Id);
        var after = await (await anonymous.GetAsync(url)).ReadAsAsync<AvailabilityResponse>();

        Assert.Equal(At(9, 0), before.Slots[0].Start);
        Assert.Equal(At(17, 30), before.Slots[^1].Start); // last 30-minute slot before 18:00
        Assert.Contains(before.Slots, s => s.Start == At(10, 0));
        // 09:45, 10:00 and 10:15 all overlap 10:00–10:30; 10:30 is free again.
        Assert.DoesNotContain(during.Slots, s => s.Start == At(9, 45) || s.Start == At(10, 0) || s.Start == At(10, 15));
        Assert.Contains(during.Slots, s => s.Start == At(9, 30));
        Assert.Contains(during.Slots, s => s.Start == At(10, 30));
        Assert.Equal(before.Slots.Count, after.Slots.Count);
    }

    [Fact]
    public async Task Availability_returns_the_shift_or_null_on_a_day_off()
    {
        var setup = await CreateAsync(factory);
        var workDay = DateOnly.FromDateTime(At(10, 0).DateTime);
        var dayOff = workDay.AddDays(1);
        var onlyOneDay = new SetWorkingHoursRequest(
            [new WorkingDayRequest(workDay.DayOfWeek, new TimeOnly(9, 0), new TimeOnly(17, 0))]);
        (await setup.Admin.PutAsJsonAsync($"/api/staff/{setup.Staff.Id}/working-hours", onlyOneDay, TestData.Json))
            .EnsureSuccessStatusCode();
        var anonymous = factory.CreateClient();
        string Url(DateOnly d) => $"/api/availability?staffId={setup.Staff.Id}&serviceId={setup.Service.Id}&date={d:yyyy-MM-dd}";

        var working = await (await anonymous.GetAsync(Url(workDay))).ReadAsAsync<AvailabilityResponse>();
        var off = await (await anonymous.GetAsync(Url(dayOff))).ReadAsAsync<AvailabilityResponse>();

        Assert.Equal(new ShiftResponse(new TimeOnly(9, 0), new TimeOnly(17, 0)), working.Shift);
        Assert.NotEmpty(working.Slots);
        Assert.Null(off.Shift);
        Assert.Empty(off.Slots);
    }

    [Fact]
    public async Task Availability_can_exclude_the_callers_own_appointment_so_it_can_move_by_less_than_its_length()
    {
        var setup = await CreateAsync(factory, durationMinutes: 45);
        var owner = await factory.CreateCustomerClientAsync();
        var otherCustomer = await factory.CreateCustomerClientAsync();
        var booked = await (await setup.BookAsync(owner, At(10, 0))).ReadAsAsync<AppointmentResponse>();
        var date = DateOnly.FromDateTime(At(10, 0).DateTime);
        var url = $"/api/availability?staffId={setup.Staff.Id}&serviceId={setup.Service.Id}&date={date:yyyy-MM-dd}" +
                  $"&excludeAppointmentId={booked.Id}";

        var forOwner = await (await owner.GetAsync(url)).ReadAsAsync<AvailabilityResponse>();
        var forAdmin = await (await setup.Admin.GetAsync(url)).ReadAsAsync<AvailabilityResponse>();
        var forOtherCustomer = await (await otherCustomer.GetAsync(url)).ReadAsAsync<AvailabilityResponse>();
        var forAnonymous = await (await factory.CreateClient().GetAsync(url)).ReadAsAsync<AvailabilityResponse>();

        // Owner and admin: 10:15 is offered because the appointment itself does not block it.
        Assert.Contains(forOwner.Slots, s => s.Start == At(10, 15));
        Assert.Contains(forAdmin.Slots, s => s.Start == At(10, 15));
        // Anyone else: the parameter is ignored, the appointment stays busy (nothing is revealed).
        Assert.DoesNotContain(forOtherCustomer.Slots, s => s.Start == At(10, 15) || s.Start == At(10, 0));
        Assert.DoesNotContain(forAnonymous.Slots, s => s.Start == At(10, 15) || s.Start == At(10, 0));

        var moved = await owner.RescheduleAsync(booked.Id, At(10, 15));
        Assert.Equal(HttpStatusCode.OK, moved.StatusCode);
        Assert.Equal(At(11, 0), (await moved.ReadAsAsync<AppointmentResponse>()).End);
    }

    // ---------- D-30 / D-31 ----------

    [Fact]
    public async Task Staff_with_upcoming_appointments_cannot_be_deactivated_until_they_are_cancelled()
    {
        var setup = await CreateAsync(factory);
        var customer = await factory.CreateCustomerClientAsync();
        var booked = await (await setup.BookAsync(customer, At(10, 0))).ReadAsAsync<AppointmentResponse>();

        var refused = await setup.Admin.DeleteAsync($"/api/staff/{setup.Staff.Id}");
        var refusedViaPut = await setup.Admin.PutAsJsonAsync($"/api/staff/{setup.Staff.Id}",
            new UpdateStaffRequest("Test Staff", null, null, IsActive: false));
        await customer.CancelAsync(booked.Id);
        var allowed = await setup.Admin.DeleteAsync($"/api/staff/{setup.Staff.Id}");

        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, refusedViaPut.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, allowed.StatusCode);
    }

    [Fact]
    public async Task Service_with_upcoming_appointments_can_be_deactivated_and_appointments_stay()
    {
        var setup = await CreateAsync(factory);
        var customer = await factory.CreateCustomerClientAsync();
        var booked = await (await setup.BookAsync(customer, At(10, 0))).ReadAsAsync<AppointmentResponse>();

        var response = await setup.Admin.DeleteAsync($"/api/services/{setup.Service.Id}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var after = await (await customer.GetAsync($"/api/appointments/{booked.Id}")).ReadAsAsync<AppointmentResponse>();
        Assert.Equal(AppointmentStatus.Scheduled, after.Status);
    }

    [Fact]
    public async Task Working_hours_change_that_excludes_an_appointment_returns_409_and_keeps_old_hours()
    {
        var setup = await CreateAsync(factory);
        await setup.BookAsync(await factory.CreateCustomerClientAsync(), At(16, 0));
        var mornings = Enum.GetValues<DayOfWeek>()
            .Select(d => new WorkingDayRequest(d, new TimeOnly(9, 0), new TimeOnly(12, 0))).ToList();
        var untilFive = Enum.GetValues<DayOfWeek>()
            .Select(d => new WorkingDayRequest(d, new TimeOnly(9, 0), new TimeOnly(17, 0))).ToList();
        var url = $"/api/staff/{setup.Staff.Id}/working-hours";

        var refused = await setup.Admin.PutAsJsonAsync(url, new SetWorkingHoursRequest(mornings), TestData.Json);
        var hoursAfterRefusal = await (await setup.Admin.GetAsync(url)).ReadAsAsync<List<WorkingHoursResponse>>();
        var allowed = await setup.Admin.PutAsJsonAsync(url, new SetWorkingHoursRequest(untilFive), TestData.Json);

        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        Assert.Contains("outside", await refused.Content.ReadAsStringAsync());
        Assert.All(hoursAfterRefusal, h => Assert.Equal(new TimeOnly(18, 0), h.EndTime));
        Assert.Equal(HttpStatusCode.OK, allowed.StatusCode); // 16:00–16:30 still fits in 09:00–17:00
    }
}
