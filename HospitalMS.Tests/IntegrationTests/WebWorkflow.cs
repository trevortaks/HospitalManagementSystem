using System.Net;
using System.Text.RegularExpressions;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Constants;
using HospitalMS.Common.Time;
using HospitalMS.Data.Persistence;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Mvc.Testing.Handlers;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ApiAuthController = HospitalMS.API.Controllers.AuthController;
using WebAuthController = HospitalMS.Web.Controllers.AuthController;

namespace HospitalMS.Tests.IntegrationTests;

/// <summary>The real web app, API and PostgreSQL, for tests that follow people through the pages and submit their forms.</summary>
public abstract class WebWorkflow(string? timeZone = null) : IAsyncLifetime
{
    protected const string Password = "a-long-password";
    protected const string SetupPassword = "only-the-operator-knows";
    private static readonly string PasswordHash = new PasswordHasher().HashPassword(Password);

    private readonly PostgresDatabase _database = new();
    protected HospitalDbContext CreateContext() => _database.CreateContext();
    private WebApplicationFactory<ApiAuthController> _api = null!;
    private WebApplicationFactory<WebAuthController> _web = null!;

    public virtual async Task InitializeAsync()
    {
        await _database.InitializeAsync();
        _api = new WebApplicationFactory<ApiAuthController>().WithWebHostBuilder(host =>
        {
            host.UseSetting("ConnectionStrings:hospitalms", _database.ConnectionString);
            host.UseSetting(AdminSetupGate.SettingName, SetupPassword);
            host.UseSetting(HospitalClock.Setting, timeZone);
            ConfigureApi(host);
        });
        _web = CreateWeb();
    }

    private WebApplicationFactory<WebAuthController> CreateWeb() =>
        new WebApplicationFactory<WebAuthController>().WithWebHostBuilder(host =>
        {
            host.UseEnvironment("Production");
            host.UseStaticWebAssets(); // the files of a build; only published ones are found without this
            host.UseSetting("ConnectionStrings:hospitalms", _database.ConnectionString);
            host.UseSetting(JwtSecret.SettingName, "test-only-secret-of-at-least-32-characters");
            host.UseSetting(HospitalClock.Setting, timeZone);
            host.UseSetting("RateLimiting:SignUpsPerMinutePerAddress", "100");
            host.UseSetting("RateLimiting:RecoveriesPerMinutePerAddress", "100");
            ConfigureWeb(host);
            host.ConfigureTestServices(services => services.AddHttpClient("HospitalAPI")
                .ConfigurePrimaryHttpMessageHandler(() => _api.Server.CreateHandler()));
        });

    /// <summary>What a deploy does to the web app: a new process that knows only what was stored.</summary>
    protected async Task RestartWebAsync()
    {
        await _web.DisposeAsync();
        _web = CreateWeb();
    }

    /// <summary>A browser that keeps its cookies when the web app restarts.</summary>
    protected PageBrowser Browser(CookieContainer cookies) => new(_web.CreateDefaultClient(
        new Uri("https://localhost"), new RedirectHandler(), new CookieContainerHandler(cookies)));

    /// <summary>Settings of the API that a test needs.</summary>
    protected virtual void ConfigureApi(IWebHostBuilder host) { }

    /// <summary>Settings of the web app that a test needs.</summary>
    protected virtual void ConfigureWeb(IWebHostBuilder host) { }

    public virtual async Task DisposeAsync()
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

    /// <summary>A service as the API puts it together, for tests that need no signed-in user.</summary>
    protected T Service<T>() where T : notnull => _api.Services.CreateScope().ServiceProvider.GetRequiredService<T>();

    /// <summary>Serves the web app on a free local port, for a real browser, and returns its address.</summary>
    protected string Listen()
    {
        _ = _api.Server;
        _web.UseKestrel(options => options.Listen(IPAddress.Loopback, 0));
        _web.StartServer();
        return _web.ClientOptions.BaseAddress.ToString();
    }

    protected PageBrowser Browser() => new(_web.CreateClient(
        new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") })); // the session cookie is Secure

    protected async Task<PageBrowser> SignInAsync(string username, string password = Password, PageBrowser? browser = null)
    {
        browser ??= Browser();
        var page = await browser.SubmitAsync("/auth/login", "/auth/login", ("Username", username), ("Password", password));
        Assert.DoesNotContain("Invalid username or password", page);
        return browser;
    }

    /// <summary>The text of a PDF that the app made, which it must show in the browser and let nobody keep.</summary>
    protected static async Task<string> ReadPdfAsync(PageBrowser browser, string url)
    {
        using var response = await browser.GetAsync(url);
        Assert.True(response.IsSuccessStatusCode, $"{url}: {(int)response.StatusCode}");
        Assert.Equal("application/pdf", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("inline", response.Content.Headers.ContentDisposition?.DispositionType);
        Assert.EndsWith(".pdf", response.Content.Headers.ContentDisposition?.FileName?.Trim('"'));
        Assert.True(response.Headers.CacheControl?.NoStore);
        return PdfText.Read(await response.Content.ReadAsByteArrayAsync());
    }

    protected sealed class PageBrowser(HttpClient client)
    {
        public async Task<HttpStatusCode> StatusAsync(string url) => (await client.GetAsync(url)).StatusCode;

        public async Task<string> OpenAsync(string url) => await ReadAsync(await client.GetAsync(url));

        /// <summary>Opens a page for its form token, posts to <paramref name="action"/> and follows the redirect.</summary>
        public async Task<string> SubmitAsync(string page, string action, params (string Name, string Value)[] fields) =>
            await ReadAsync(await PostAsync(page, action, fields));

        public async Task<HttpStatusCode> SubmitStatusAsync(string page, string action, params (string Name, string Value)[] fields) =>
            (await PostAsync(page, action, fields)).StatusCode;

        /// <summary>As <see cref="SubmitAsync"/>, with a file, as a form with a file field sends it.</summary>
        public async Task<string> UploadAsync(string page, string action, string field, string fileName, string type, byte[] file, params (string Name, string Value)[] fields)
        {
            var form = new MultipartFormDataContent { { new StringContent(await TokenAsync(page)), "__RequestVerificationToken" } };
            foreach (var (name, value) in fields) form.Add(new StringContent(value), name);
            var content = new ByteArrayContent(file);
            content.Headers.ContentType = new(type);
            form.Add(content, field, fileName);
            return await ReadAsync(await client.PostAsync(action, form));
        }

        public Task<HttpResponseMessage> GetAsync(string url) => client.GetAsync(url);

        private async Task<string> TokenAsync(string page)
        {
            var token = Regex.Match(await OpenAsync(page), "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;
            Assert.NotEmpty(token);
            return token;
        }

        private async Task<HttpResponseMessage> PostAsync(string page, string action, (string Name, string Value)[] fields)
        {
            var token = await TokenAsync(page);
            var form = fields.Append(("__RequestVerificationToken", token))
                .Select(f => new KeyValuePair<string, string>(f.Item1, f.Item2));
            return await client.PostAsync(action, new FormUrlEncodedContent(form));
        }

        private static async Task<string> ReadAsync(HttpResponseMessage response)
        {
            var body = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
            Assert.True(response.IsSuccessStatusCode, $"{response.RequestMessage!.RequestUri}: {(int)response.StatusCode}");
            return body;
        }
    }
}
