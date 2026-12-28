using System.Net;
using System.Security.Claims;
using System.Text.Encodings.Web;
using FluentAssertions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WebApi.Helpers;

namespace UnitTest;

/// <summary>
/// Runs the API's own limit and proxy setup in a small host with low limits. The main API under
/// test has high limits so the other tests are not blocked.
/// </summary>
public class RequestLimitsTest
{
    [Fact]
    public async Task GivenTwoUsersOnOneAddress_WhenOneReachesTheLimit_ThenTheOtherIsNotBlocked()
    {
        await using var host = await StartHost();

        (await host.Send("/write", user: "admin")).Should().Be(HttpStatusCode.OK);
        (await host.Send("/write", user: "admin")).Should().Be(HttpStatusCode.OK);
        (await host.Send("/write", user: "admin")).Should().Be(HttpStatusCode.TooManyRequests);
        (await host.Send("/write", user: "scorer")).Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task GivenNoTrustedProxies_WhenForwardedAddressChanges_ThenTheLimitStillApplies()
    {
        await using var host = await StartHost();

        (await host.Send("/login", forwardedFor: "203.0.113.1")).Should().Be(HttpStatusCode.OK);
        (await host.Send("/login", forwardedFor: "203.0.113.2")).Should().Be(HttpStatusCode.OK);
        (await host.Send("/login", forwardedFor: "203.0.113.3")).Should().Be(HttpStatusCode.TooManyRequests);
    }

    [Theory]
    // Through Cloudflare, another proxy (one entry has a port), Container Apps and nginx.
    [InlineData("203.0.113.7, 104.16.1.1:443, 20.1.2.3, 100.100.1.1, 10.40.0.5", "203.0.113.7")]
    // The client sent its own value first.
    [InlineData("1.2.3.4, 203.0.113.7, 104.16.1.1, 100.100.1.1", "203.0.113.7")]
    // Not through Cloudflare, while pretending to be.
    [InlineData("1.2.3.4, 104.16.1.1, 203.0.113.7, 100.100.1.1", "203.0.113.7")]
    [InlineData("2001:db8::7, 2606:4700::1, 10.40.0.5", "2001:db8::7")]
    public async Task GivenTrustedProxies_WhenForwarded_ThenTheRealClientAddressIsUsed(string forwardedFor, string expected)
    {
        await using var host = await StartHost("127.0.0.0/8, 10.40.0.0/16,100.100.0.0/16,104.16.0.0/13,2606:4700::/32,20.1.2.3");

        (await host.GetAddress(forwardedFor)).Should().Be(expected);
    }

    [Fact]
    public async Task GivenTrustedProxies_WhenClientsDiffer_ThenEachHasItsOwnLimit()
    {
        await using var host = await StartHost("127.0.0.0/8");

        for (var attempt = 0; attempt < 2; attempt++)
            (await host.Send("/login", forwardedFor: "203.0.113.1")).Should().Be(HttpStatusCode.OK);

        // A made-up first entry does not help the blocked client.
        (await host.Send("/login", forwardedFor: "9.9.9.9, 203.0.113.1")).Should().Be(HttpStatusCode.TooManyRequests);
        (await host.Send("/login", forwardedFor: "203.0.113.2")).Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task GivenAnonymousReaders_WhenTheirAddressReachesTheLimit_ThenSignedInUsersAreNotBlocked()
    {
        await using var host = await StartHost("127.0.0.0/8");

        for (var attempt = 0; attempt < 2; attempt++)
            (await host.Send("/read", forwardedFor: "203.0.113.1")).Should().Be(HttpStatusCode.OK);

        (await host.Send("/read", forwardedFor: "203.0.113.1")).Should().Be(HttpStatusCode.TooManyRequests);
        (await host.Send("/read", user: "scorer", forwardedFor: "203.0.113.1")).Should().Be(HttpStatusCode.OK);
        (await host.Send("/read", forwardedFor: "203.0.113.2")).Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public void GivenAnyReadThatNeedsNoSignIn_ThenItHasARateLimit()
    {
        var unlimited = typeof(WebApi.Controllers.MatchController).Assembly.GetTypes()
            .Where(type => type.IsSubclassOf(typeof(ControllerBase)))
            .SelectMany(type => type.GetMethods())
            .Where(method => method.IsDefined(typeof(HttpGetAttribute), true)
                && !method.IsDefined(typeof(AuthorizeAttribute), true)
                && !method.IsDefined(typeof(EnableRateLimitingAttribute), true)
                && !method.DeclaringType!.IsDefined(typeof(EnableRateLimitingAttribute), true))
            .Select(method => $"{method.DeclaringType!.Name}.{method.Name}");

        unlimited.Should().BeEmpty();
    }

    [Fact]
    public async Task GivenOneIpv6Network_WhenTheAddressChanges_ThenTheLimitStillApplies()
    {
        await using var host = await StartHost("127.0.0.0/8");

        (await host.Send("/login", forwardedFor: "2001:db8:1:1::1")).Should().Be(HttpStatusCode.OK);
        (await host.Send("/login", forwardedFor: "2001:db8:1:1::2")).Should().Be(HttpStatusCode.OK);
        (await host.Send("/login", forwardedFor: "2001:db8:1:1::3")).Should().Be(HttpStatusCode.TooManyRequests);
        (await host.Send("/login", forwardedFor: "2001:db8:1:2::1")).Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public void GivenFailedLogins_WhenTheLimitIsReached_ThenOnlyThatAccountIsBlockedUntilTheWindowEnds()
    {
        var clock = new TestClock();
        var limiter = new FailedLoginLimiter(
            Options.Create(new RateLimitSettings { FailedLoginPermitLimit = 2, FailedLoginWindowSeconds = 60 }), clock);

        limiter.TryStartAttempt("admin").Should().BeTrue();
        limiter.Reset("admin");
        limiter.TryStartAttempt("admin").Should().BeTrue();
        limiter.TryStartAttempt("admin").Should().BeTrue();
        limiter.TryStartAttempt("admin").Should().BeFalse();
        limiter.TryStartAttempt("scorer").Should().BeTrue();

        clock.Now += TimeSpan.FromSeconds(61);
        limiter.TryStartAttempt("admin").Should().BeTrue();
    }

    private static async Task<TestHost> StartHost(string trustedNetworks = "")
    {
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ProxySettings:TrustedNetworks"] = trustedNetworks,
            ["RateLimitSettings:AnonymousWritePermitLimit"] = "2",
            ["RateLimitSettings:AuthenticatedWritePermitLimit"] = "2",
            ["RateLimitSettings:ReadPermitLimit"] = "2"
        });
        builder.Services.AddRequestRateLimits(builder.Configuration);
        builder.Services.AddTrustedProxies(builder.Configuration);
        builder.Services.AddAuthorization();
        builder.Services.AddAuthentication("Test").AddScheme<AuthenticationSchemeOptions, TestAuthentication>("Test", null);

        var app = builder.Build();
        app.UseForwardedHeaders();
        app.UseAuthenticationWithRateLimits();
        app.MapPost("/write", () => Results.Ok()).RequireRateLimiting("authenticated-write");
        app.MapPost("/read", () => Results.Ok()).RequireRateLimiting("read");
        app.MapPost("/login", () => Results.Ok()).RequireRateLimiting("anonymous-write");
        app.MapGet("/address", (HttpContext context) => context.Connection.RemoteIpAddress!.ToString());
        await app.StartAsync();

        return new TestHost(app, new HttpClient { BaseAddress = new Uri(app.Urls.Single()) });
    }

    private sealed record TestHost(WebApplication App, HttpClient Client) : IAsyncDisposable
    {
        public async Task<HttpStatusCode> Send(string path, string? user = null, string? forwardedFor = null)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, path);
            if (user != null) request.Headers.Add("X-Test-User", user);
            if (forwardedFor != null) request.Headers.Add("X-Forwarded-For", forwardedFor);
            using var response = await Client.SendAsync(request);
            return response.StatusCode;
        }

        public async Task<string> GetAddress(string forwardedFor)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "/address");
            request.Headers.Add("X-Forwarded-For", forwardedFor);
            using var response = await Client.SendAsync(request);
            return await response.Content.ReadAsStringAsync();
        }

        public async ValueTask DisposeAsync()
        {
            Client.Dispose();
            await App.DisposeAsync();
        }
    }

    private sealed class TestClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 12, 24, 12, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class TestAuthentication(
        IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var user = Request.Headers["X-Test-User"].ToString();
            if (user.Length == 0)
                return Task.FromResult(AuthenticateResult.NoResult());

            var identity = new ClaimsIdentity([new Claim(ClaimTypes.Name, user)], Scheme.Name);
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name)));
        }
    }
}
