using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using HospitalMS.Data.Persistence;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using ApiAuthController = HospitalMS.API.Controllers.AuthController;
using WebAuthController = HospitalMS.Web.Controllers.AuthController;

namespace HospitalMS.Tests.IntegrationTests;

/// <summary>Signs in through the real web app, which calls the real API. Only the user store is faked.</summary>
public sealed class SignInRateLimitTests : IDisposable
{
    private const int PerUsername = 3;
    private const int PerAddress = 8;
    private const string Proxy = "172.18.0.1";
    private const string PeerHeader = "Test-Peer";
    private const string CorrectPassword = "correct";
    private const string TooMany = "Too many sign-in attempts. Try again in a minute.";
    private const string Invalid = "Invalid username or password.";

    private readonly WebApplicationFactory<ApiAuthController> _api;
    private readonly WebApplicationFactory<WebAuthController> _web;
    private readonly HttpClient _browser;
    private string? _formToken;

    public SignInRateLimitTests()
    {
        var users = new Mock<IUserService>();
        users.Setup(s => s.LoginAsync(It.IsAny<LoginRequest>(), It.IsAny<CancellationToken>()))
            .Returns((LoginRequest request, CancellationToken _) => request.Password == CorrectPassword
                ? Task.FromResult(new AuthResponse("token", request.Username, "Nurse", DateTime.UtcNow.AddHours(1), Guid.NewGuid()))
                : Task.FromException<AuthResponse>(new UnauthorizedAccessException()));

        _api = new WebApplicationFactory<ApiAuthController>().WithWebHostBuilder(host =>
        {
            host.UseSetting("RateLimiting:SignInsPerMinutePerUsername", PerUsername.ToString());
            host.ConfigureTestServices(services =>
            {
                services.AddSingleton(users.Object);
                // The API creates its schema at startup; skip that without needing a database.
                services.AddDbContext<HospitalDbContext>(options => options.AddInterceptors(new NoDatabase(), new NoCommands()));
            });
        });

        _web = new WebApplicationFactory<WebAuthController>().WithWebHostBuilder(host =>
        {
            host.UseEnvironment("Production");
            host.UseSetting("JwtSettings:Secret", "test-only-secret-of-at-least-32-characters");
            host.UseSetting("RateLimiting:SignInsPerMinutePerAddress", PerAddress.ToString());
            host.UseSetting("ForwardedHeaders:TrustedProxy", Proxy);
            host.ConfigureTestServices(services =>
            {
                services.AddTransient<IStartupFilter, PeerAddressFilter>();
                services.AddHttpClient("HospitalAPI")
                    .ConfigurePrimaryHttpMessageHandler(() => _api.Server.CreateHandler());
            });
        });

        _browser = _web.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
    }

    [Fact]
    public async Task UserOverTheLimit_IsToldToWait_AndOthersCanStillSignIn()
    {
        for (var i = 0; i < PerUsername; i++)
        {
            await AssertShows(HttpStatusCode.OK, Invalid, await SignIn("alice", "wrong"));
        }

        await AssertShows(HttpStatusCode.TooManyRequests, TooMany, await SignIn("alice", CorrectPassword));

        // Same address, different user.
        Assert.Equal(HttpStatusCode.Redirect, (await SignIn("bob", CorrectPassword)).StatusCode);
    }

    [Fact]
    public async Task UsernameSpellingAndClientAddress_DoNotGiveExtraAttempts()
    {
        await SignIn("alice", "wrong", client: "203.0.113.1");
        await SignIn("ALICE", "wrong", client: "203.0.113.2");
        await SignIn(" Alice ", "wrong", client: "203.0.113.3");

        await AssertShows(HttpStatusCode.TooManyRequests, TooMany, await SignIn("alice", "wrong", client: "203.0.113.4"));
    }

    [Fact]
    public async Task AddressOverTheLimit_IsToldToWait_AndOtherAddressesCanStillSignIn()
    {
        for (var i = 0; i < PerAddress; i++)
        {
            await AssertShows(HttpStatusCode.OK, Invalid, await SignIn($"guess{i}", "wrong", client: "203.0.113.1"));
        }

        await AssertShows(HttpStatusCode.TooManyRequests, TooMany, await SignIn("bob", CorrectPassword, client: "203.0.113.1"));
        Assert.Equal(HttpStatusCode.Redirect, (await SignIn("bob", CorrectPassword, client: "203.0.113.2")).StatusCode);
    }

    [Fact]
    public async Task ForwardedAddress_IsIgnored_WhenNotSentByTheProxy()
    {
        for (var i = 0; i < PerAddress; i++)
        {
            await SignIn($"guess{i}", "wrong", client: $"203.0.113.{i}", peer: "172.18.0.9");
        }

        await AssertShows(HttpStatusCode.TooManyRequests, TooMany,
            await SignIn("bob", CorrectPassword, client: "203.0.113.200", peer: "172.18.0.9"));
    }

    [Fact]
    public async Task AddressesPrependedByTheClient_AreIgnored()
    {
        for (var i = 0; i < PerAddress; i++)
        {
            await SignIn($"guess{i}", "wrong", client: $"198.51.100.{i}, 203.0.113.1");
        }

        await AssertShows(HttpStatusCode.TooManyRequests, TooMany,
            await SignIn("bob", CorrectPassword, client: "198.51.100.200, 203.0.113.1"));
    }

    [Fact]
    public async Task Registrations_DoNotUseUpSignIns()
    {
        using var api = _api.CreateClient();
        HttpResponseMessage last = null!;
        for (var i = 0; i < 11; i++)
        {
            last = await api.PostAsJsonAsync("/api/auth/register", new RegisterRequest($"new{i}", "n@test.com", "x", "Nurse"));
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, last.StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await SignIn("bob", CorrectPassword)).StatusCode);
    }

    public void Dispose()
    {
        _browser.Dispose();
        _web.Dispose();
        _api.Dispose();
    }

    private async Task<HttpResponseMessage> SignIn(
        string username, string password, string client = "203.0.113.1", string peer = Proxy)
    {
        _formToken ??= await GetFormToken();
        var request = new HttpRequestMessage(HttpMethod.Post, "/auth/login")
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["Username"] = username,
                ["Password"] = password,
                ["__RequestVerificationToken"] = _formToken
            })
        };
        request.Headers.Add("X-Forwarded-For", client);
        request.Headers.Add(PeerHeader, peer);
        return await _browser.SendAsync(request);
    }

    /// <summary>Opens the login page, as a browser does; the form is refused without its token.</summary>
    private async Task<string> GetFormToken()
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/auth/login");
        request.Headers.Add(PeerHeader, Proxy);
        var page = await (await _browser.SendAsync(request)).Content.ReadAsStringAsync();
        return Regex.Match(page, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;
    }

    private static async Task AssertShows(HttpStatusCode status, string message, HttpResponseMessage response)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Contains(message, await response.Content.ReadAsStringAsync());
    }

    /// <summary>TestServer has no sockets, so take the connection's address from a test header.</summary>
    private sealed class PeerAddressFilter : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use((context, proceed) =>
            {
                // Kestrel listens dual-stack in the container and reports IPv4 peers this way.
                context.Connection.RemoteIpAddress =
                    IPAddress.Parse(context.Request.Headers[PeerHeader].ToString()).MapToIPv6();
                return proceed(context);
            });
            next(app);
        };
    }

    private sealed class NoDatabase : DbConnectionInterceptor
    {
        public override ValueTask<InterceptionResult> ConnectionOpeningAsync(
            DbConnection connection, ConnectionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(InterceptionResult.Suppress());
    }

    private sealed class NoCommands : DbCommandInterceptor
    {
        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(InterceptionResult<int>.SuppressWithResult(0));
    }
}
