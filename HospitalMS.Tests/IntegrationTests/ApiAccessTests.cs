using System.Data.Common;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using HospitalMS.API.Controllers;
using HospitalMS.Business.Services;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Constants;
using HospitalMS.Data.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Moq;

namespace HospitalMS.Tests.IntegrationTests;

/// <summary>Who the real API lets in. Every request here is refused before it would need a database.</summary>
public sealed class ApiAccessTests : IDisposable
{
    private static readonly Guid ActiveUser = Guid.NewGuid();
    private readonly WebApplicationFactory<AuthController> _api;

    public ApiAccessTests()
    {
        var users = new Mock<IUserService>();
        users.Setup(s => s.IsCurrentAsync(ActiveUser, It.IsAny<string>(), It.IsAny<Guid?>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);

        _api = new WebApplicationFactory<AuthController>().WithWebHostBuilder(host => host.ConfigureTestServices(services =>
        {
            services.AddSingleton(users.Object);
            services.RemoveDatabase();
        }));
    }

    [Fact]
    public void OnlyListedEndpoints_AnswerWithoutAnAccount()
    {
        var actions = _api.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .Select(e => (Action: e.Metadata.GetMetadata<ControllerActionDescriptor>(), e.Metadata))
            .Where(e => e.Action is not null)
            .ToArray();

        var open = actions
            .Where(e => e.Metadata.GetMetadata<IAllowAnonymous>() is not null || e.Metadata.GetMetadata<IAuthorizeData>() is null)
            .Select(e => $"{e.Action!.ControllerName}.{e.Action.ActionName}")
            .Distinct()
            .Order(StringComparer.Ordinal);

        Assert.Equal(ExpectedOpen, open);
    }

    private static readonly string[] ExpectedOpen =
    [
        "Auth.ForgotPassword", // always the same answer
        "Auth.Login",
        "Auth.Options", // whether passwords can be replaced by email
        "Auth.Register", // needs the setup password, and only until the first Admin exists
        "Auth.ResetPassword", // the secret of a link is the key
        "Auth.SecondFactor", // needs the secret of the first step
        "Auth.SetupRequired",
        "Auth.SignUp",
        "Auth.VerifyEmail", // the secret of a link is the key
        "CalendarFeed.Events" // the secret in the address is the key
    ];

    [Theory]
    [InlineData("GET", "/api/users")]
    [InlineData("POST", "/api/users")]
    [InlineData("GET", "/api/users/search")]
    [InlineData("GET", "/api/users/0b8f7a52-5a3c-4f0e-9d43-0c3b8b1b7a10/activity")]
    [InlineData("PUT", "/api/users/0b8f7a52-5a3c-4f0e-9d43-0c3b8b1b7a10/active")]
    [InlineData("POST", "/api/users/0b8f7a52-5a3c-4f0e-9d43-0c3b8b1b7a10/reset-password")]
    [InlineData("POST", "/api/users/0b8f7a52-5a3c-4f0e-9d43-0c3b8b1b7a10/reset-second-factor")]
    [InlineData("GET", "/api/attention")]
    [InlineData("GET", "/api/messages")]
    [InlineData("GET", "/api/messages/settings")]
    [InlineData("PUT", "/api/messages/settings")]
    [InlineData("PUT", "/api/messages/templates/Email/AppointmentBooked")]
    [InlineData("POST", "/api/messages/0b8f7a52-5a3c-4f0e-9d43-0c3b8b1b7a10/retry")]
    [InlineData("POST", "/api/messages/set-aside")]
    [InlineData("GET", "/api/finance/refunds")]
    [InlineData("POST", "/api/finance/refunds")]
    [InlineData("POST", "/api/finance/refunds/0b8f7a52-5a3c-4f0e-9d43-0c3b8b1b7a10/approve")]
    [InlineData("POST", "/api/finance/credit-notes/0b8f7a52-5a3c-4f0e-9d43-0c3b8b1b7a10/approve")]
    [InlineData("GET", "/api/finance/shifts")]
    [InlineData("GET", "/api/finance/reports/balances")]
    [InlineData("PUT", "/api/finance/rules")]
    [InlineData("GET", "/api/patients")]
    [InlineData("GET", "/api/appointments")]
    [InlineData("POST", "/api/appointments")]
    [InlineData("GET", "/api/pick-lists/patients?q=doe")]
    [InlineData("GET", "/api/patient-link-requests/pending")]
    [InlineData("POST", "/api/patient-link-requests/0b8f7a52-5a3c-4f0e-9d43-0c3b8b1b7a10/approve")]
    public async Task Patients_CannotReachStaffEndpoints(string method, string url)
    {
        Assert.Equal(HttpStatusCode.Unauthorized, await SendAsync(method, url, role: null));
        Assert.Equal(HttpStatusCode.Forbidden, await SendAsync(method, url, UserRoles.Patient));
    }

    [Theory]
    [InlineData(UserRoles.Doctor)]
    [InlineData(UserRoles.Nurse)]
    [InlineData(UserRoles.Receptionist)]
    [InlineData(UserRoles.HRManager)]
    public async Task OnlyAdmins_ManageAccounts_AndMessages(string role)
    {
        Assert.Equal(HttpStatusCode.Forbidden, await SendAsync("POST", "/api/users", role));
        Assert.Equal(HttpStatusCode.Forbidden, await SendAsync("PUT", "/api/messages/settings", role));
        Assert.Equal(HttpStatusCode.Forbidden, await SendAsync("GET", "/api/messages", role));
    }

    [Theory]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    [InlineData(UserRoles.Doctor, HttpStatusCode.Forbidden)]
    [InlineData(UserRoles.AccountsManager, HttpStatusCode.Forbidden)]
    [InlineData(UserRoles.Patient, HttpStatusCode.Forbidden)]
    [InlineData(UserRoles.Admin, HttpStatusCode.OK)]
    public async Task OnlyAdmins_SeeTheStateOfTheBackups(string? role, HttpStatusCode expected) =>
        Assert.Equal(expected, await SendAsync("GET", "/diagnostics/backups", role));

    [Theory]
    [InlineData(UserRoles.Doctor)]
    [InlineData(UserRoles.Nurse)]
    [InlineData(UserRoles.Pharmacist)]
    public async Task OnlyTheFrontDesk_LinksAccounts(string role) =>
        Assert.Equal(HttpStatusCode.Forbidden, await SendAsync("GET", "/api/patient-link-requests/pending", role));

    [Fact]
    public async Task OnlyAdmins_RemoveLinks() =>
        Assert.Equal(HttpStatusCode.Forbidden,
            await SendAsync("POST", $"/api/patient-link-requests/{Guid.NewGuid()}/revoke", UserRoles.Receptionist));

    [Fact]
    public async Task Staff_CannotUseThePortal() =>
        Assert.Equal(HttpStatusCode.Forbidden, await SendAsync("GET", "/api/portal/appointments", UserRoles.Doctor));

    [Fact]
    public async Task Token_StopsWorking_WhenItsAccountIsNoLongerActive() =>
        Assert.Equal(HttpStatusCode.Unauthorized, await SendAsync("GET", "/api/users", UserRoles.Admin, userId: Guid.NewGuid()));

    [Fact]
    public async Task OtherWebsites_CannotReadTheApi()
    {
        using var client = _api.CreateClient();
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/users");
        request.Headers.Add("Origin", "https://evil.example");
        Assert.False((await client.SendAsync(request)).Headers.Contains("Access-Control-Allow-Origin"));
    }

    private async Task<HttpStatusCode> SendAsync(string method, string url, string? role, Guid? userId = null)
    {
        using var client = _api.CreateClient();
        var request = new HttpRequestMessage(new HttpMethod(method), url);
        if (method == "POST") request.Content = JsonContent.Create(new { });
        if (role is not null)
        {
            var token = _api.Services.GetRequiredService<IJwtTokenProvider>()
                .GenerateToken((userId ?? ActiveUser).ToString(), "someone", [role]);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }
        return (await client.SendAsync(request)).StatusCode;
    }

    public void Dispose() => _api.Dispose();
}
