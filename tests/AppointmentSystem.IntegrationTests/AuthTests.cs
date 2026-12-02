using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using AppointmentSystem.Api.Domain;
using AppointmentSystem.Api.Features.Auth;
using AppointmentSystem.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace AppointmentSystem.IntegrationTests;

[Collection(ApiCollection.Name)]
public class AuthTests(ApiFactory factory)
{
    // ---------- Registration ----------

    [Fact]
    public async Task Register_ignores_role_in_body_and_creates_customer()
    {
        var client = factory.CreateClient();
        var email = AuthClientExtensions.NewEmail();

        // Raw JSON, because RegisterRequest has no Role property at all.
        var response = await client.PostAsJsonAsync("/api/auth/register", new
        {
            fullName = "Sneaky User",
            email,
            password = AuthClientExtensions.DefaultPassword,
            role = "Admin",
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var user = await response.Content.ReadFromJsonAsync<UserResponse>();
        Assert.Equal("Customer", user!.Role);

        await using var db = factory.CreateDbContext();
        Assert.Equal(Role.Customer, (await db.Users.SingleAsync(u => u.Email == email)).Role);
    }

    [Fact]
    public async Task Register_stores_a_password_hash_not_the_password()
    {
        var client = factory.CreateClient();
        var email = AuthClientExtensions.NewEmail();

        await client.RegisterAsync(email);

        await using var db = factory.CreateDbContext();
        var user = await db.Users.SingleAsync(u => u.Email == email);
        Assert.NotEqual(AuthClientExtensions.DefaultPassword, user.PasswordHash);
        Assert.DoesNotContain(AuthClientExtensions.DefaultPassword, user.PasswordHash);
    }

    [Fact]
    public async Task Register_with_existing_email_in_different_case_returns_409()
    {
        var client = factory.CreateClient();
        var email = AuthClientExtensions.NewEmail();
        await client.RegisterAsync(email);

        var response = await client.RegisterAsync(email.ToUpperInvariant());

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Email_with_capital_I_registers_and_logs_in_regardless_of_case()
    {
        // "I" is the risky letter: with Turkish culture rules "I".ToLower() would be "ı".
        var unique = Guid.NewGuid().ToString("N")[..8];
        var registeredAs = $"ILKER.Ilgaz.{unique}@Example.COM";
        var client = factory.CreateClient();

        var register = await client.RegisterAsync(registeredAs);

        Assert.Equal(HttpStatusCode.Created, register.StatusCode);
        Assert.Equal($"ilker.ilgaz.{unique}@example.com", (await register.ReadAsAsync<UserResponse>()).Email);
        Assert.Equal(HttpStatusCode.OK,
            (await client.LoginAsync($"ilker.ilgaz.{unique}@example.com", AuthClientExtensions.DefaultPassword)).StatusCode);
        Assert.Equal(HttpStatusCode.OK,
            (await client.LoginAsync($"ILKER.ILGAZ.{unique}@EXAMPLE.COM", AuthClientExtensions.DefaultPassword)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,
            (await client.RegisterAsync($"ilker.ilgaz.{unique}@example.com")).StatusCode);
    }

    [Theory]
    [InlineData("not-an-email", "Long-enough-1")]
    [InlineData("valid@example.com", "short")]
    public async Task Register_with_invalid_input_returns_400(string email, string password)
    {
        var response = await factory.CreateClient().RegisterAsync(email, password);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // ---------- Login ----------

    [Fact]
    public async Task Login_returns_token_with_user_id_and_role()
    {
        var client = factory.CreateClient();
        var email = AuthClientExtensions.NewEmail();
        await client.RegisterAsync(email);

        var response = await client.LoginAsync(email.ToUpperInvariant(), AuthClientExtensions.DefaultPassword);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var auth = await response.Content.ReadFromJsonAsync<AuthResponse>();
        var token = new JsonWebToken(auth!.AccessToken);
        Assert.Equal(auth.User.Id.ToString(), token.Subject);
        Assert.Equal("Customer", token.GetClaim("role").Value);
        Assert.True(auth.ExpiresAt > DateTimeOffset.UtcNow);
    }

    [Fact]
    public async Task Wrong_password_and_unknown_email_give_the_same_401()
    {
        var client = factory.CreateClient();
        var email = AuthClientExtensions.NewEmail();
        await client.RegisterAsync(email);

        var wrongPassword = await client.LoginAsync(email, "Wrong-password-1");
        var unknownEmail = await client.LoginAsync(AuthClientExtensions.NewEmail(), "Wrong-password-1");

        Assert.Equal(HttpStatusCode.Unauthorized, wrongPassword.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknownEmail.StatusCode);
        var first = await wrongPassword.Content.ReadFromJsonAsync<Microsoft.AspNetCore.Mvc.ProblemDetails>();
        var second = await unknownEmail.Content.ReadFromJsonAsync<Microsoft.AspNetCore.Mvc.ProblemDetails>();
        Assert.Equal(first!.Title, second!.Title);
    }

    [Fact]
    public async Task Inactive_user_cannot_log_in()
    {
        var client = factory.CreateClient();
        var email = AuthClientExtensions.NewEmail();
        await client.RegisterAsync(email);
        await using (var db = factory.CreateDbContext())
        {
            await db.Users.Where(u => u.Email == email).ExecuteUpdateAsync(s => s.SetProperty(u => u.IsActive, false));
        }

        var response = await client.LoginAsync(email, AuthClientExtensions.DefaultPassword);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // ---------- Me / token validation ----------

    [Fact]
    public async Task Me_returns_the_logged_in_user()
    {
        var client = await factory.CreateCustomerClientAsync();

        var response = await client.GetAsync("/api/auth/me");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var me = await response.Content.ReadFromJsonAsync<UserResponse>();
        Assert.Equal("Customer", me!.Role);
    }

    [Fact]
    public async Task Me_without_token_returns_401_problem_details()
    {
        var response = await factory.CreateClient().GetAsync("/api/auth/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Token_signed_with_another_key_is_rejected()
    {
        var token = CreateToken(signingKey: new string('x', 32), expires: DateTime.UtcNow.AddMinutes(10));

        var response = await SendWithToken("/api/auth/me", token);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Expired_token_is_rejected()
    {
        var token = CreateToken(factory.JwtSigningKey, expires: DateTime.UtcNow.AddMinutes(-5));

        var response = await SendWithToken("/api/auth/me", token);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // ---------- Admin seeding ----------

    [Fact]
    public async Task Seeded_admin_can_log_in_with_admin_role()
    {
        var response = await factory.CreateClient().LoginAsync(factory.AdminEmail, factory.AdminPassword);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var auth = await response.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.Equal("Admin", auth!.User.Role);
    }

    [Fact]
    public async Task Admin_seeder_is_idempotent()
    {
        factory.CreateClient(); // make sure the app (and the first seed) has started

        using (var scope = factory.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<AdminSeeder>().SeedAsync();
        }

        await using var db = factory.CreateDbContext();
        Assert.Equal(1, await db.Users.CountAsync(u => u.Role == Role.Admin));
    }

    // ---------- Role-based authorization ----------

    [Fact]
    public async Task Admin_only_endpoint_allows_admin()
    {
        var admin = await factory.CreateAdminClientAsync();

        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync("/test/admin-only")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync("/test/staff-or-admin")).StatusCode);
    }

    [Fact]
    public async Task Customer_gets_403_on_admin_and_staff_endpoints()
    {
        var customer = await factory.CreateCustomerClientAsync();

        Assert.Equal(HttpStatusCode.Forbidden, (await customer.GetAsync("/test/admin-only")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await customer.GetAsync("/test/staff-or-admin")).StatusCode);
    }

    [Fact]
    public async Task Endpoint_without_attribute_requires_login()
    {
        var anonymous = factory.CreateClient();
        var customer = await factory.CreateCustomerClientAsync();

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/test/no-attribute")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await customer.GetAsync("/test/no-attribute")).StatusCode);
    }

    // ---------- OpenAPI ----------

    [Fact]
    public async Task OpenApi_document_declares_bearer_scheme()
    {
        var json = await factory.CreateClient().GetStringAsync("/openapi/v1.json");

        Assert.Contains("\"bearer\"", json);
        Assert.Contains("\"/api/auth/login\"", json);
    }

    private string CreateToken(string signingKey, DateTime expires)
    {
        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = "AppointmentSystem",
            Audience = "AppointmentSystem",
            IssuedAt = expires.AddMinutes(-60),
            NotBefore = expires.AddMinutes(-60),
            Expires = expires,
            Subject = new ClaimsIdentity([new Claim("sub", "1"), new Claim("role", "Admin")]),
            SigningCredentials = new SigningCredentials(
                TokenService.CreateSigningKey(signingKey), SecurityAlgorithms.HmacSha256),
        };
        return new JsonWebTokenHandler().CreateToken(descriptor);
    }

    private Task<HttpResponseMessage> SendWithToken(string url, string token)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client.GetAsync(url);
    }
}
