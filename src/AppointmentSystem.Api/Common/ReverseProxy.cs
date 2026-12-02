using System.Net;
using Microsoft.AspNetCore.HttpOverrides;

namespace AppointmentSystem.Api.Common;

/// <summary>
/// Accepts X-Forwarded-For / X-Forwarded-Proto only from the proxies listed in <c>ReverseProxy:KnownProxies</c>
/// (D-49). From anyone else the headers are ignored, so a client cannot pick its own IP and escape the
/// per-IP login rate limit. With an empty list (the default, e.g. local development) no proxy is trusted.
/// </summary>
public static class ReverseProxy
{
    public const string KnownProxiesKey = "ReverseProxy:KnownProxies";

    public static IServiceCollection AddReverseProxySupport(this IServiceCollection services)
    {
        // Read lazily from IConfiguration so tests can set the trusted proxy.
        services.AddOptions<ForwardedHeadersOptions>().Configure<IConfiguration>((options, configuration) =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;

            // Only the last hop is used: the address our proxy saw. Anything a client wrote into
            // X-Forwarded-For itself stays to the left of it and is ignored.
            options.ForwardLimit = 1;

            // The framework trusts loopback by default; trust exactly the configured proxies instead.
            options.KnownIPNetworks.Clear();
            options.KnownProxies.Clear();
            foreach (var value in configuration.GetSection(KnownProxiesKey).Get<string[]>() ?? [])
            {
                if (!IPAddress.TryParse(value, out var address))
                {
                    throw new InvalidOperationException($"{KnownProxiesKey} contains an invalid IP address: '{value}'.");
                }

                options.KnownProxies.Add(address);
            }
        });

        return services;
    }
}
