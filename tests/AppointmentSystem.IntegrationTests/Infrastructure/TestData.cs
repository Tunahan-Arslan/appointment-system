using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using AppointmentSystem.Api.Features.Services;
using AppointmentSystem.Api.Features.Staff;

namespace AppointmentSystem.IntegrationTests.Infrastructure;

/// <summary>JSON settings matching the API (enums as strings) and helpers that create test data through the API.</summary>
public static class TestData
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    public static async Task<T> ReadAsAsync<T>(this HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<T>(Json))!;

    public static string UniqueName(string prefix) => $"{prefix} {Guid.NewGuid():N}";

    public static async Task<ServiceResponse> CreateServiceAsync(
        this HttpClient admin, int durationMinutes = 30, decimal price = 250m)
    {
        var response = await admin.PostAsJsonAsync("/api/services",
            new CreateServiceRequest(UniqueName("Service"), "Test service", durationMinutes, price));
        response.EnsureSuccessStatusCode();
        return await response.ReadAsAsync<ServiceResponse>();
    }

    public static async Task<(StaffResponse Staff, string Email)> CreateStaffAsync(this HttpClient admin)
    {
        var email = AuthClientExtensions.NewEmail();
        var response = await admin.PostAsJsonAsync("/api/staff", new CreateStaffRequest(
            "Test Staff", email, AuthClientExtensions.DefaultPassword, PhoneNumber: null, Title: "Stylist"));
        response.EnsureSuccessStatusCode();
        return (await response.ReadAsAsync<StaffResponse>(), email);
    }
}
