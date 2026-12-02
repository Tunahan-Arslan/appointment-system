using System.Net;
using System.Net.Http.Json;
using AppointmentSystem.Api.Domain;
using AppointmentSystem.Api.Features.Auth;
using AppointmentSystem.Api.Features.Services;
using AppointmentSystem.Api.Features.Staff;
using AppointmentSystem.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace AppointmentSystem.IntegrationTests;

[Collection(ApiCollection.Name)]
public class StaffTests(ApiFactory factory)
{
    // ---------- Creating staff ----------

    [Fact]
    public async Task Admin_creates_staff_who_can_log_in_with_staff_role()
    {
        var admin = await factory.CreateAdminClientAsync();

        var (staff, email) = await admin.CreateStaffAsync();

        var login = await factory.CreateClient().LoginAsync(email, AuthClientExtensions.DefaultPassword);
        var auth = await login.ReadAsAsync<AuthResponse>();
        Assert.Equal("Staff", auth.User.Role);
        Assert.Equal(staff.Id, auth.User.StaffId);
    }

    [Fact]
    public async Task Only_admin_can_create_staff()
    {
        var request = new CreateStaffRequest("Someone", AuthClientExtensions.NewEmail(),
            AuthClientExtensions.DefaultPassword, null, null);
        var customer = await factory.CreateCustomerClientAsync();
        var staffClient = await CreateStaffClientAsync(await factory.CreateAdminClientAsync());

        Assert.Equal(HttpStatusCode.Unauthorized,
            (await factory.CreateClient().PostAsJsonAsync("/api/staff", request)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await customer.PostAsJsonAsync("/api/staff", request)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await staffClient.Client.PostAsJsonAsync("/api/staff", request)).StatusCode);
    }

    [Fact]
    public async Task Staff_with_existing_email_returns_409()
    {
        var admin = await factory.CreateAdminClientAsync();
        var (_, email) = await admin.CreateStaffAsync();

        var response = await admin.PostAsJsonAsync("/api/staff", new CreateStaffRequest(
            "Duplicate", email, AuthClientExtensions.DefaultPassword, null, null));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Public_staff_response_does_not_contain_email_or_phone()
    {
        var admin = await factory.CreateAdminClientAsync();
        var (staff, email) = await admin.CreateStaffAsync();

        var json = await factory.CreateClient().GetStringAsync($"/api/staff/{staff.Id}");

        Assert.DoesNotContain(email, json);
        Assert.DoesNotContain("phone", json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Staff_details_with_contact_data_are_for_admins_only()
    {
        var admin = await factory.CreateAdminClientAsync();
        var created = await admin.PostAsJsonAsync("/api/staff", new CreateStaffRequest(
            "Detail Staff", AuthClientExtensions.NewEmail(), AuthClientExtensions.DefaultPassword, "+905551112233", "Kuaför"));
        var staff = await created.ReadAsAsync<StaffResponse>();
        var url = $"/api/staff/{staff.Id}/details";

        var details = await (await admin.GetAsync(url)).ReadAsAsync<StaffDetailsResponse>();
        var asCustomer = await (await factory.CreateCustomerClientAsync()).GetAsync(url);
        var (_, staffClient) = await CreateStaffClientAsync(admin);
        var asStaff = await staffClient.GetAsync(url);
        var asAnonymous = await factory.CreateClient().GetAsync(url);

        Assert.Equal("+905551112233", details.PhoneNumber);
        Assert.Contains("@", details.Email);
        Assert.Equal(HttpStatusCode.Forbidden, asCustomer.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, asStaff.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, asAnonymous.StatusCode);
    }

    // ---------- Deactivation ----------

    [Fact]
    public async Task Delete_deactivates_staff_and_their_login()
    {
        var admin = await factory.CreateAdminClientAsync();
        var (staff, email) = await admin.CreateStaffAsync();

        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/api/staff/{staff.Id}")).StatusCode);

        await using (var db = factory.CreateDbContext())
        {
            var row = await db.StaffMembers.Include(s => s.User).SingleAsync(s => s.Id == staff.Id);
            Assert.False(row.IsActive);
            Assert.False(row.User.IsActive);
        }

        var anonymous = factory.CreateClient();
        var list = await (await anonymous.GetAsync("/api/staff")).ReadAsAsync<List<StaffResponse>>();
        Assert.DoesNotContain(list, s => s.Id == staff.Id);
        Assert.Equal(HttpStatusCode.NotFound, (await anonymous.GetAsync($"/api/staff/{staff.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await anonymous.LoginAsync(email, AuthClientExtensions.DefaultPassword)).StatusCode);
    }

    [Fact]
    public async Task Update_can_reactivate_staff()
    {
        var admin = await factory.CreateAdminClientAsync();
        var (staff, email) = await admin.CreateStaffAsync();
        await admin.DeleteAsync($"/api/staff/{staff.Id}");

        var response = await admin.PutAsJsonAsync($"/api/staff/{staff.Id}",
            new UpdateStaffRequest("Renamed Staff", "+905551234567", "Senior stylist", IsActive: true));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Renamed Staff", (await response.ReadAsAsync<StaffResponse>()).FullName);
        Assert.Equal(HttpStatusCode.OK,
            (await factory.CreateClient().LoginAsync(email, AuthClientExtensions.DefaultPassword)).StatusCode);
    }

    // ---------- Services offered ----------

    [Fact]
    public async Task Set_services_and_filter_staff_by_service()
    {
        var admin = await factory.CreateAdminClientAsync();
        var service = await admin.CreateServiceAsync();
        var (withService, _) = await admin.CreateStaffAsync();
        var (withoutService, _) = await admin.CreateStaffAsync();

        var response = await admin.PutAsJsonAsync($"/api/staff/{withService.Id}/services",
            new SetStaffServicesRequest([service.Id]));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains((await response.ReadAsAsync<StaffResponse>()).Services, s => s.Id == service.Id);

        var filtered = await (await factory.CreateClient().GetAsync($"/api/staff?serviceId={service.Id}"))
            .ReadAsAsync<List<StaffResponse>>();
        Assert.Contains(filtered, s => s.Id == withService.Id);
        Assert.DoesNotContain(filtered, s => s.Id == withoutService.Id);
    }

    [Fact]
    public async Task Set_services_replaces_the_previous_list()
    {
        var admin = await factory.CreateAdminClientAsync();
        var first = await admin.CreateServiceAsync();
        var second = await admin.CreateServiceAsync();
        var (staff, _) = await admin.CreateStaffAsync();
        await admin.PutAsJsonAsync($"/api/staff/{staff.Id}/services", new SetStaffServicesRequest([first.Id]));

        var response = await admin.PutAsJsonAsync($"/api/staff/{staff.Id}/services",
            new SetStaffServicesRequest([second.Id]));

        var services = (await response.ReadAsAsync<StaffResponse>()).Services;
        Assert.Equal([second.Id], services.Select(s => s.Id));
    }

    [Fact]
    public async Task Unknown_or_inactive_service_cannot_be_assigned()
    {
        var admin = await factory.CreateAdminClientAsync();
        var inactive = await admin.CreateServiceAsync();
        await admin.DeleteAsync($"/api/services/{inactive.Id}");
        var (staff, _) = await admin.CreateStaffAsync();

        var unknown = await admin.PutAsJsonAsync($"/api/staff/{staff.Id}/services",
            new SetStaffServicesRequest([999999]));
        var deactivated = await admin.PutAsJsonAsync($"/api/staff/{staff.Id}/services",
            new SetStaffServicesRequest([inactive.Id]));

        Assert.Equal(HttpStatusCode.BadRequest, unknown.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, deactivated.StatusCode);
    }

    [Fact]
    public async Task Saving_services_keeps_the_assignment_of_a_deactivated_service()
    {
        // Scenario from the admin UI: a service is deactivated, the admin saves the staff member's services
        // without changes (the UI only knows the active ones), then the service is reactivated.
        var admin = await factory.CreateAdminClientAsync();
        var deactivated = await admin.CreateServiceAsync();
        var other = await admin.CreateServiceAsync();
        var (staff, _) = await admin.CreateStaffAsync();
        await admin.PutAsJsonAsync($"/api/staff/{staff.Id}/services", new SetStaffServicesRequest([deactivated.Id, other.Id]));
        await admin.DeleteAsync($"/api/services/{deactivated.Id}");

        var details = await (await admin.GetAsync($"/api/staff/{staff.Id}/details")).ReadAsAsync<StaffDetailsResponse>();
        var save = await admin.PutAsJsonAsync($"/api/staff/{staff.Id}/services",
            new SetStaffServicesRequest(details.Services.Select(s => s.Id).ToList()));
        await admin.PutAsJsonAsync($"/api/services/{deactivated.Id}",
            new UpdateServiceRequest(deactivated.Name, null, deactivated.DurationMinutes, deactivated.Price, IsActive: true));

        Assert.Equal([other.Id], details.Services.Select(s => s.Id));
        Assert.Equal([deactivated.Id], details.InactiveServices.Select(s => s.Id));
        Assert.Equal(HttpStatusCode.OK, save.StatusCode);
        var after = await (await admin.GetAsync($"/api/staff/{staff.Id}")).ReadAsAsync<StaffResponse>();
        Assert.Contains(after.Services, s => s.Id == deactivated.Id);
        Assert.Contains(after.Services, s => s.Id == other.Id);
    }

    [Fact]
    public async Task Unchecking_an_active_service_still_removes_it_but_not_inactive_ones()
    {
        var admin = await factory.CreateAdminClientAsync();
        var deactivated = await admin.CreateServiceAsync();
        var removed = await admin.CreateServiceAsync();
        var (staff, _) = await admin.CreateStaffAsync();
        await admin.PutAsJsonAsync($"/api/staff/{staff.Id}/services", new SetStaffServicesRequest([deactivated.Id, removed.Id]));
        await admin.DeleteAsync($"/api/services/{deactivated.Id}");

        var save = await admin.PutAsJsonAsync($"/api/staff/{staff.Id}/services", new SetStaffServicesRequest([]));

        Assert.Equal(HttpStatusCode.OK, save.StatusCode);
        var details = await (await admin.GetAsync($"/api/staff/{staff.Id}/details")).ReadAsAsync<StaffDetailsResponse>();
        Assert.Empty(details.Services);
        Assert.Equal([deactivated.Id], details.InactiveServices.Select(s => s.Id));
    }

    // ---------- Working hours ----------

    [Fact]
    public async Task Admin_sets_weekly_schedule_and_anyone_can_read_it_monday_first()
    {
        var admin = await factory.CreateAdminClientAsync();
        var (staff, _) = await admin.CreateStaffAsync();

        // Raw JSON with "HH:mm" times and day names, as a browser would send it.
        var response = await admin.PutAsJsonAsync($"/api/staff/{staff.Id}/working-hours", new
        {
            days = new[]
            {
                new { dayOfWeek = "Saturday", startTime = "10:00", endTime = "14:00" },
                new { dayOfWeek = "Monday", startTime = "09:00", endTime = "18:00" },
            },
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var hours = await (await factory.CreateClient().GetAsync($"/api/staff/{staff.Id}/working-hours"))
            .ReadAsAsync<List<WorkingHoursResponse>>();
        Assert.Equal([DayOfWeek.Monday, DayOfWeek.Saturday], hours.Select(h => h.DayOfWeek));
        Assert.Equal(new TimeOnly(9, 0), hours[0].StartTime);
        Assert.Equal(new TimeOnly(18, 0), hours[0].EndTime);
    }

    [Fact]
    public async Task Two_shifts_on_the_same_day_are_rejected()
    {
        var admin = await factory.CreateAdminClientAsync();
        var (staff, _) = await admin.CreateStaffAsync();

        var response = await admin.PutAsJsonAsync($"/api/staff/{staff.Id}/working-hours",
            new SetWorkingHoursRequest(
            [
                new(DayOfWeek.Monday, new TimeOnly(9, 0), new TimeOnly(13, 0)),
                new(DayOfWeek.Monday, new TimeOnly(12, 0), new TimeOnly(18, 0)),
            ]), TestData.Json);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await using var db = factory.CreateDbContext();
        Assert.False(await db.WorkingHours.AnyAsync(w => w.StaffMemberId == staff.Id));
    }

    [Fact]
    public async Task End_before_start_is_rejected()
    {
        var admin = await factory.CreateAdminClientAsync();
        var (staff, _) = await admin.CreateStaffAsync();

        var response = await admin.PutAsJsonAsync($"/api/staff/{staff.Id}/working-hours",
            new SetWorkingHoursRequest([new(DayOfWeek.Tuesday, new TimeOnly(18, 0), new TimeOnly(9, 0))]),
            TestData.Json);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task New_schedule_replaces_the_old_one()
    {
        var admin = await factory.CreateAdminClientAsync();
        var (staff, _) = await admin.CreateStaffAsync();
        await SetHoursAsync(admin, staff.Id, DayOfWeek.Monday, DayOfWeek.Tuesday);

        await SetHoursAsync(admin, staff.Id, DayOfWeek.Wednesday);

        var hours = await (await admin.GetAsync($"/api/staff/{staff.Id}/working-hours"))
            .ReadAsAsync<List<WorkingHoursResponse>>();
        Assert.Equal([DayOfWeek.Wednesday], hours.Select(h => h.DayOfWeek));
    }

    [Fact]
    public async Task Staff_can_set_own_hours_but_not_someone_elses()
    {
        var admin = await factory.CreateAdminClientAsync();
        var (self, client) = await CreateStaffClientAsync(admin);
        var (other, _) = await admin.CreateStaffAsync();

        var own = await SetHoursAsync(client, self.Id, DayOfWeek.Friday);
        var foreign = await SetHoursAsync(client, other.Id, DayOfWeek.Friday);

        Assert.Equal(HttpStatusCode.OK, own.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, foreign.StatusCode);
    }

    [Fact]
    public async Task Customer_cannot_set_working_hours()
    {
        var admin = await factory.CreateAdminClientAsync();
        var (staff, _) = await admin.CreateStaffAsync();
        var customer = await factory.CreateCustomerClientAsync();

        var response = await SetHoursAsync(customer, staff.Id, DayOfWeek.Monday);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    private static Task<HttpResponseMessage> SetHoursAsync(HttpClient client, int staffId, params DayOfWeek[] days) =>
        client.PutAsJsonAsync($"/api/staff/{staffId}/working-hours",
            new SetWorkingHoursRequest(days.Select(d => new WorkingDayRequest(d, new TimeOnly(9, 0), new TimeOnly(17, 0))).ToList()),
            TestData.Json);

    private async Task<(StaffResponse Staff, HttpClient Client)> CreateStaffClientAsync(HttpClient admin)
    {
        var (staff, email) = await admin.CreateStaffAsync();
        var client = await factory.CreateClient().AuthenticateAsync(email, AuthClientExtensions.DefaultPassword);
        return (staff, client);
    }
}
