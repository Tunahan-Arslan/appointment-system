using System.Net.Http.Headers;
using System.Net.Http.Json;
using AppointmentSystem.Api.Features.Auth;

namespace AppointmentSystem.IntegrationTests.Infrastructure;

public static class AuthClientExtensions
{
    public const string DefaultPassword = "Correct-Horse-1";

    public static string NewEmail() => $"{Guid.NewGuid():N}@example.com";

    public static Task<HttpResponseMessage> RegisterAsync(
        this HttpClient client, string email, string password = DefaultPassword, string? phoneNumber = null) =>
        client.PostAsJsonAsync("/api/auth/register",
            new RegisterRequest("Test Customer", email, password, phoneNumber));

    public static Task<HttpResponseMessage> LoginAsync(this HttpClient client, string email, string password) =>
        client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, password));

    /// <summary>Logs in and returns a client whose requests carry the bearer token.</summary>
    public static async Task<HttpClient> AuthenticateAsync(this HttpClient client, string email, string password)
    {
        var response = await client.LoginAsync(email, password);
        response.EnsureSuccessStatusCode();
        var auth = await response.Content.ReadFromJsonAsync<AuthResponse>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);
        return client;
    }

    /// <summary>Registers a new customer (optionally with a phone number) and returns an authenticated client for it.</summary>
    public static async Task<HttpClient> CreateCustomerClientAsync(this ApiFactory factory, string? phoneNumber = null)
    {
        var client = factory.CreateClient();
        var email = NewEmail();
        (await client.RegisterAsync(email, phoneNumber: phoneNumber)).EnsureSuccessStatusCode();
        return await client.AuthenticateAsync(email, DefaultPassword);
    }

    public static Task<HttpClient> CreateAdminClientAsync(this ApiFactory factory) =>
        factory.CreateClient().AuthenticateAsync(factory.AdminEmail, factory.AdminPassword);
}
