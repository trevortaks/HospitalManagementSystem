using System.Net;
using System.Text.RegularExpressions;
using HospitalMS.Business;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Constants;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ApiAuthController = HospitalMS.API.Controllers.AuthController;
using WebAuthController = HospitalMS.Web.Controllers.AuthController;

namespace HospitalMS.Tests.IntegrationTests;

/// <summary>Follows people through the real web app, API and PostgreSQL, submitting the forms the pages show.</summary>
public abstract class WorkflowTestBase : IAsyncLifetime
{
    protected const string Password = "a-long-password";
    protected const string SetupPassword = "only-the-operator-knows";
    private static readonly string PasswordHash = new PasswordHasher().HashPassword(Password);

    protected readonly PostgresDatabase _database = new();
    private WebApplicationFactory<ApiAuthController> _api = null!;
    private WebApplicationFactory<WebAuthController> _web = null!;

    protected virtual string TimeZone => "";

    public async Task InitializeAsync()
    {
        await _database.InitializeAsync();
        var timeZone = TimeZone;
        _api = new WebApplicationFactory<ApiAuthController>().WithWebHostBuilder(host =>
        {
            host.UseSetting("ConnectionStrings:hospitalms", _database.ConnectionString);
            host.UseSetting(HospitalTime.Setting, timeZone);
            host.UseSetting(AdminSetupGate.SettingName, SetupPassword);
        });
        _web = new WebApplicationFactory<WebAuthController>().WithWebHostBuilder(host =>
        {
            host.UseEnvironment("Production");
            host.UseSetting(HospitalTime.Setting, timeZone);
            host.UseSetting(JwtSecret.SettingName, "test-only-secret-of-at-least-32-characters");
            host.UseSetting("RateLimiting:SignUpsPerMinutePerAddress", "100");
            host.ConfigureTestServices(services => services.AddHttpClient("HospitalAPI")
                .ConfigurePrimaryHttpMessageHandler(() => _api.Server.CreateHandler()));
        });
    }

    public async Task DisposeAsync()
    {
        await _web.DisposeAsync();
        await _api.DisposeAsync();
        await _database.DisposeAsync();
    }

    protected static string Iso(DateTime utc) => utc.ToString("yyyy-MM-ddTHH:mm:ssZ");

    protected async Task<T> AddAsync<T>(T entity) where T : class
    {
        _ = _api.Server; // starting the API creates the tables
        await using var context = _database.CreateContext();
        context.Add(entity);
        await context.SaveChangesAsync();
        return entity;
    }

    protected Task<User> AddStaffAsync(string username, string role, Guid? patientId = null)
    {
        var user = TestFixtures.CreateUser(username: username, role: role);
        user.PasswordHash = PasswordHash;
        user.LinkedPatientId = patientId;
        return AddAsync(user);
    }

    protected async Task<(Patient Record, PageBrowser Browser)> AddPatientAccountAsync(string username, string firstName)
    {
        var record = await AddAsync(TestFixtures.CreatePatient(firstName: firstName));
        await AddStaffAsync(username, UserRoles.Patient, record.Id);
        return (record, await SignInAsync(username));
    }

    protected async Task<Appointment> SingleAppointmentAsync()
    {
        await using var context = _database.CreateContext();
        return await context.Appointments.AsNoTracking().SingleAsync();
    }

    protected PageBrowser Browser() => new(_web.CreateClient(
        new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") })); // the session cookie is Secure

    protected async Task<PageBrowser> SignInAsync(string username)
    {
        var browser = Browser();
        var page = await browser.SubmitAsync("/auth/login", "/auth/login", ("Username", username), ("Password", Password));
        Assert.DoesNotContain("Invalid username or password", page);
        return browser;
    }

    protected sealed class PageBrowser(HttpClient client)
    {
        public async Task<HttpStatusCode> StatusAsync(string url) => (await client.GetAsync(url)).StatusCode;

        public async Task<string> OpenAsync(string url) => await ReadAsync(await client.GetAsync(url));

        /// <summary>Opens a page for its form token, posts to <paramref name="action"/> and follows the redirect.</summary>
        public async Task<string> SubmitAsync(string page, string action, params (string Name, string Value)[] fields)
        {
            var token = Regex.Match(await OpenAsync(page), "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;
            Assert.NotEmpty(token);
            var form = fields.Append(("__RequestVerificationToken", token))
                .Select(f => new KeyValuePair<string, string>(f.Item1, f.Item2));
            return await ReadAsync(await client.PostAsync(action, new FormUrlEncodedContent(form)));
        }

        private static async Task<string> ReadAsync(HttpResponseMessage response)
        {
            var body = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
            Assert.True(response.IsSuccessStatusCode, $"{response.RequestMessage!.RequestUri}: {(int)response.StatusCode}");
            return body;
        }
    }
}
