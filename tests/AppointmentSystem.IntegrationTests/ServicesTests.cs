using System.Net;
using System.Net.Http.Json;
using AppointmentSystem.Api.Features.Services;
using AppointmentSystem.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace AppointmentSystem.IntegrationTests;

[Collection(ApiCollection.Name)]
public class ServicesTests(ApiFactory factory)
{
    [Fact]
    public async Task Admin_creates_service_and_anyone_can_read_it()
    {
        var admin = await factory.CreateAdminClientAsync();

        var response = await admin.PostAsJsonAsync("/api/services",
            new CreateServiceRequest(TestData.UniqueName("Haircut"), "Classic cut", 45, 500m));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.NotNull(response.Headers.Location);
        var created = await response.ReadAsAsync<ServiceResponse>();

        var anonymous = factory.CreateClient();
        var fetched = await (await anonymous.GetAsync($"/api/services/{created.Id}")).ReadAsAsync<ServiceResponse>();
        Assert.Equal(45, fetched.DurationMinutes);
        Assert.Equal(500m, fetched.Price);
    }

    [Fact]
    public async Task Only_admin_can_create_services()
    {
        var request = new CreateServiceRequest(TestData.UniqueName("Nails"), null, 30, 100m);
        var customer = await factory.CreateCustomerClientAsync();

        Assert.Equal(HttpStatusCode.Unauthorized,
            (await factory.CreateClient().PostAsJsonAsync("/api/services", request)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await customer.PostAsJsonAsync("/api/services", request)).StatusCode);
    }

    [Theory]
    [InlineData(7)]     // not a multiple of 5
    [InlineData(0)]     // below minimum
    [InlineData(600)]   // above maximum (8 hours)
    public async Task Invalid_duration_returns_400(int minutes)
    {
        var admin = await factory.CreateAdminClientAsync();

        var response = await admin.PostAsJsonAsync("/api/services",
            new CreateServiceRequest(TestData.UniqueName("Bad"), null, minutes, 100m));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Duplicate_name_in_different_case_returns_409_using_turkish_rules()
    {
        var admin = await factory.CreateAdminClientAsync();
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var first = await admin.PostAsJsonAsync("/api/services",
            new CreateServiceRequest($"Saç kesimi {suffix}", null, 30, 100m));
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);

        var response = await admin.PostAsJsonAsync("/api/services",
            new CreateServiceRequest($"SAÇ KESİMİ {suffix}", null, 30, 100m));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Delete_deactivates_instead_of_removing()
    {
        var admin = await factory.CreateAdminClientAsync();
        var service = await admin.CreateServiceAsync();

        var response = await admin.DeleteAsync($"/api/services/{service.Id}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        // Row still exists, only inactive.
        await using (var db = factory.CreateDbContext())
        {
            Assert.False((await db.Services.SingleAsync(s => s.Id == service.Id)).IsActive);
        }

        // Hidden from the public, visible to admins on request.
        var anonymous = factory.CreateClient();
        var publicList = await (await anonymous.GetAsync("/api/services")).ReadAsAsync<List<ServiceResponse>>();
        Assert.DoesNotContain(publicList, s => s.Id == service.Id);
        Assert.Equal(HttpStatusCode.NotFound, (await anonymous.GetAsync($"/api/services/{service.Id}")).StatusCode);

        var adminList = await (await admin.GetAsync("/api/services?includeInactive=true"))
            .ReadAsAsync<List<ServiceResponse>>();
        Assert.Contains(adminList, s => s.Id == service.Id && !s.IsActive);
    }

    [Fact]
    public async Task Customer_cannot_see_inactive_services_even_when_asking()
    {
        var admin = await factory.CreateAdminClientAsync();
        var service = await admin.CreateServiceAsync();
        await admin.DeleteAsync($"/api/services/{service.Id}");
        var customer = await factory.CreateCustomerClientAsync();

        var list = await (await customer.GetAsync("/api/services?includeInactive=true"))
            .ReadAsAsync<List<ServiceResponse>>();

        Assert.DoesNotContain(list, s => s.Id == service.Id);
    }

    [Fact]
    public async Task Update_changes_fields_and_can_reactivate()
    {
        var admin = await factory.CreateAdminClientAsync();
        var service = await admin.CreateServiceAsync();
        await admin.DeleteAsync($"/api/services/{service.Id}");

        var response = await admin.PutAsJsonAsync($"/api/services/{service.Id}",
            new UpdateServiceRequest(service.Name, "Updated", 60, 750m, IsActive: true));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = await response.ReadAsAsync<ServiceResponse>();
        Assert.Equal(60, updated.DurationMinutes);
        Assert.Equal(750m, updated.Price);
        Assert.True(updated.IsActive);
    }

    [Fact]
    public async Task Unknown_service_returns_404()
    {
        var admin = await factory.CreateAdminClientAsync();

        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync("/api/services/999999")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.DeleteAsync("/api/services/999999")).StatusCode);
    }
}
