using System.Net;
using AppointmentSystem.IntegrationTests.Infrastructure;

namespace AppointmentSystem.IntegrationTests;

/// <summary>Own factory (and database) with a low limit, so other tests are not affected.</summary>
public class RateLimitedApiFactory : ApiFactory
{
    public const int Limit = 3;
    protected override int LoginPermitLimit => Limit;
}

/// <summary>
/// A single test on purpose: the limiter keeps its counters for the lifetime of the app,
/// so several tests in this class would share (and use up) the same quota.
/// </summary>
public class LoginRateLimitTests(RateLimitedApiFactory factory) : IClassFixture<RateLimitedApiFactory>
{
    [Fact]
    public async Task Too_many_login_attempts_return_429_but_other_endpoints_still_work()
    {
        var client = factory.CreateClient();

        for (var i = 0; i < RateLimitedApiFactory.Limit; i++)
        {
            var allowed = await client.LoginAsync("nobody@example.com", "Wrong-password-1");
            Assert.Equal(HttpStatusCode.Unauthorized, allowed.StatusCode);
        }

        var blocked = await client.LoginAsync("nobody@example.com", "Wrong-password-1");

        Assert.Equal(HttpStatusCode.TooManyRequests, blocked.StatusCode);
        Assert.True(blocked.Headers.Contains("Retry-After"));
        Assert.Equal("application/problem+json", blocked.Content.Headers.ContentType?.MediaType);

        // The policy is only on login: registration is not throttled.
        var register = await client.RegisterAsync(AuthClientExtensions.NewEmail());
        Assert.Equal(HttpStatusCode.Created, register.StatusCode);
    }
}
