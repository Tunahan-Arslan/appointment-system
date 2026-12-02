using System.Net;
using AppointmentSystem.IntegrationTests.Infrastructure;

namespace AppointmentSystem.IntegrationTests;

/// <summary>Smoke tests for the HTTP pipeline: the API starts, documents itself and returns ProblemDetails.</summary>
[Collection(ApiCollection.Name)]
public class ApiPipelineTests(ApiFactory factory)
{
    [Fact]
    public async Task OpenApi_document_is_served_in_development()
    {
        var client = factory.CreateClient();

        var response = await client.GetAsync("/openapi/v1.json");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("\"openapi\"", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Swagger_ui_is_served_in_development()
    {
        var client = factory.CreateClient();

        var response = await client.GetAsync("/swagger/index.html");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Health_endpoint_is_anonymous_and_checks_the_database()
    {
        var response = await factory.CreateClient().GetAsync("/api/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Unknown_route_returns_404_problem_details_for_logged_in_user()
    {
        var client = await factory.CreateCustomerClientAsync();

        var response = await client.GetAsync("/api/does-not-exist");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Unknown_route_returns_401_for_anonymous_user()
    {
        // The fallback authorization policy also applies when no endpoint matches,
        // so anonymous callers cannot probe which routes exist.
        var response = await factory.CreateClient().GetAsync("/api/does-not-exist");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
