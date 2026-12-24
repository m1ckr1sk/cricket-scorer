namespace WebApi.Helpers;

using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using IPNetwork = System.Net.IPNetwork;

public static class RequestLimits
{
    public static IServiceCollection AddRequestRateLimits(this IServiceCollection services, IConfiguration configuration)
    {
        var settings = configuration.GetSection("RateLimitSettings").Get<RateLimitSettings>() ?? new RateLimitSettings();

        return services.AddRateLimiter(options =>
        {
            options.OnRejected = async (context, cancellationToken) =>
            {
                context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                context.HttpContext.Response.ContentType = "application/json";
                await context.HttpContext.Response.WriteAsync(
                    JsonSerializer.Serialize(new { message = "Too many requests. Please try again later." }),
                    cancellationToken);
            };

            options.AddPolicy("anonymous-write", context => FixedWindow(
                AddressKey(context), settings.AnonymousWritePermitLimit, settings.AnonymousWriteWindowSeconds));

            options.AddPolicy("authenticated-read", context => FixedWindow(
                UserKey(context), settings.AuthenticatedReadPermitLimit, settings.AuthenticatedReadWindowSeconds));

            options.AddPolicy("authenticated-write", context => FixedWindow(
                UserKey(context), settings.AuthenticatedWritePermitLimit, settings.AuthenticatedWriteWindowSeconds));
        });
    }

    /// <summary>
    /// Forwarded headers are read from right to left, and only for as long as each sender is a
    /// trusted proxy. Anything a client adds itself is to the left of its real address, so it is ignored.
    /// </summary>
    public static IServiceCollection AddTrustedProxies(this IServiceCollection services, IConfiguration configuration)
    {
        var networks = (configuration["ProxySettings:TrustedNetworks"] ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(ParseNetwork)
            .ToList();

        return services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.KnownIPNetworks.Clear();
            options.KnownProxies.Clear();

            if (networks.Count == 0)
            {
                // With empty lists the middleware would trust every sender.
                options.ForwardedHeaders = ForwardedHeaders.None;
                return;
            }

            options.ForwardedHeaders =
                ForwardedHeaders.XForwardedFor |
                ForwardedHeaders.XForwardedProto |
                ForwardedHeaders.XForwardedHost;
            options.ForwardLimit = null;

            foreach (var network in networks)
                options.KnownIPNetworks.Add(network);
        });
    }

    public static IApplicationBuilder UseAuthenticationWithRateLimits(this IApplicationBuilder app)
    {
        // The limiter needs to know who is signed in, so it must come after authentication.
        app.UseAuthentication();
        app.UseRateLimiter();
        return app.UseAuthorization();
    }

    private static IPNetwork ParseNetwork(string value)
    {
        if (value.Contains('/'))
            return IPNetwork.Parse(value);

        var address = IPAddress.Parse(value);
        return new IPNetwork(address, address.GetAddressBytes().Length * 8);
    }

    private static RateLimitPartition<string> FixedWindow(string key, int permitLimit, int windowSeconds)
    {
        return RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = permitLimit,
            Window = TimeSpan.FromSeconds(windowSeconds),
            QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
            QueueLimit = 0
        });
    }

    private static string UserKey(HttpContext context)
    {
        var name = context.User.Identity?.IsAuthenticated == true ? context.User.Identity.Name : null;
        return string.IsNullOrWhiteSpace(name) ? AddressKey(context) : $"user:{name}";
    }

    private static string AddressKey(HttpContext context)
    {
        var address = context.Connection.RemoteIpAddress;
        if (address == null)
            return "address:unknown";

        if (address.IsIPv4MappedToIPv6)
            address = address.MapToIPv4();

        // One IPv6 customer usually holds a whole /64, so count it as one address.
        if (address.AddressFamily == AddressFamily.InterNetworkV6)
            address = new IPAddress([.. address.GetAddressBytes().Take(8), .. new byte[8]]);

        return $"address:{address}";
    }
}
