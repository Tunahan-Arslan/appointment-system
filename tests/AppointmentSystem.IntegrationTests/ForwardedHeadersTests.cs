using System.Net;
using System.Net.Http.Json;
using AppointmentSystem.Api.Common;
using AppointmentSystem.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace AppointmentSystem.IntegrationTests;

/// <summary>
/// API behind a reverse proxy at <see cref="ProxyIp"/>, with a low login limit.
/// The in-memory test server has no real network connection, so the TCP peer address is simulated
/// with the <see cref="RemoteIpHeader"/> header, set before the API's own middleware runs.
/// </summary>
public class ProxiedApiFactory : ApiFactory
{
    public const string ProxyIp = "10.0.0.10";
    public const string RemoteIpHeader = "X-Test-Remote-Ip";
    public const int Limit = 2;

    protected override int LoginPermitLimit => Limit;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureAppConfiguration(config => config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            [$"{ReverseProxy.KnownProxiesKey}:0"] = ProxyIp,
        }));
        builder.ConfigureServices(services => services.AddSingleton<IStartupFilter, SimulatedRemoteIpStartupFilter>());
    }

    /// <summary>Startup filters run before Program's pipeline, i.e. before UseForwardedHeaders.</summary>
    private class SimulatedRemoteIpStartupFilter : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use((HttpContext context, Func<Task> nextMiddleware) =>
            {
                if (context.Request.Headers.TryGetValue(RemoteIpHeader, out var ip))
                {
                    context.Connection.RemoteIpAddress = IPAddress.Parse(ip.ToString());
                    context.Request.Headers.Remove(RemoteIpHeader);
                }

                return nextMiddleware();
            });
            next(app);
        };
    }
}

/// <summary>
/// Forwarded headers are accepted only from the trusted proxy (D-49), so the login rate limit counts the real
/// client behind the proxy and cannot be escaped by writing a fake X-Forwarded-For. Every test uses its own
/// client addresses, because the limiter's counters live as long as the factory.
/// </summary>
public class ForwardedHeadersTests(ProxiedApiFactory factory) : IClassFixture<ProxiedApiFactory>
{
    [Fact]
    public async Task Client_ip_and_scheme_come_from_the_trusted_proxy()
    {
        var info = await GetClientInfoAsync(ProxiedApiFactory.ProxyIp, forwardedFor: "203.0.113.5", forwardedProto: "https");

        Assert.Equal("203.0.113.5", info.Ip);
        Assert.Equal("https", info.Scheme);
    }

    [Fact]
    public async Task Forwarded_headers_from_any_other_address_are_ignored()
    {
        var info = await GetClientInfoAsync("198.51.100.20", forwardedFor: "203.0.113.6", forwardedProto: "https");

        Assert.Equal("198.51.100.20", info.Ip);
        Assert.Equal("http", info.Scheme);
    }

    [Fact]
    public async Task Only_the_address_the_proxy_saw_counts_not_what_the_client_wrote_before_it()
    {
        // A client sends "X-Forwarded-For: 1.2.3.4" itself; a proxy that appends would forward
        // "1.2.3.4, <real client>". Only the last entry (added by the trusted proxy) is used.
        var info = await GetClientInfoAsync(ProxiedApiFactory.ProxyIp, forwardedFor: "1.2.3.4, 203.0.113.7");

        Assert.Equal("203.0.113.7", info.Ip);
    }

    [Fact]
    public async Task Behind_the_proxy_each_client_has_its_own_login_limit()
    {
        for (var i = 0; i < ProxiedApiFactory.Limit; i++)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, await LoginAsync(ProxiedApiFactory.ProxyIp, "203.0.113.10"));
        }

        var sameClient = await LoginAsync(ProxiedApiFactory.ProxyIp, "203.0.113.10");
        var otherClient = await LoginAsync(ProxiedApiFactory.ProxyIp, "203.0.113.11");

        Assert.Equal(HttpStatusCode.TooManyRequests, sameClient);
        Assert.Equal(HttpStatusCode.Unauthorized, otherClient); // not throttled by the first client's attempts
    }

    [Fact]
    public async Task A_client_cannot_escape_the_limit_by_faking_X_Forwarded_For()
    {
        // Direct connection (not the proxy), a different fake address on every request.
        for (var i = 0; i < ProxiedApiFactory.Limit; i++)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, await LoginAsync("198.51.100.30", $"192.0.2.{i + 1}"));
        }

        var blocked = await LoginAsync("198.51.100.30", "192.0.2.99");

        Assert.Equal(HttpStatusCode.TooManyRequests, blocked);
    }

    private async Task<TestOnlyController.ClientInfo> GetClientInfoAsync(
        string remoteIp, string forwardedFor, string? forwardedProto = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/test/client");
        request.Headers.Add(ProxiedApiFactory.RemoteIpHeader, remoteIp);
        request.Headers.Add("X-Forwarded-For", forwardedFor);
        if (forwardedProto is not null)
        {
            request.Headers.Add("X-Forwarded-Proto", forwardedProto);
        }

        var response = await factory.CreateClient().SendAsync(request);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<TestOnlyController.ClientInfo>())!;
    }

    private async Task<HttpStatusCode> LoginAsync(string remoteIp, string forwardedFor)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
        {
            Content = JsonContent.Create(new { email = "nobody@example.com", password = "Wrong-password-1" }),
        };
        request.Headers.Add(ProxiedApiFactory.RemoteIpHeader, remoteIp);
        request.Headers.Add("X-Forwarded-For", forwardedFor);

        return (await factory.CreateClient().SendAsync(request)).StatusCode;
    }
}
