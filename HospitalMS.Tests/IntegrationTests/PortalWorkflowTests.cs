using System.Net;
using System.Text.RegularExpressions;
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
public sealed class PortalWorkflowTests : IAsyncLifetime
{
    private const string Password = "a-long-password";
    private const string SetupPassword = "only-the-operator-knows";
    private static readonly string PasswordHash = new PasswordHasher().HashPassword(Password);

    private readonly PostgresDatabase _database = new();
    private WebApplicationFactory<ApiAuthController> _api = null!;
    private WebApplicationFactory<WebAuthController> _web = null!;

    public async Task InitializeAsync()
    {
        await _database.InitializeAsync();
        _api = new WebApplicationFactory<ApiAuthController>().WithWebHostBuilder(host =>
        {
            host.UseSetting("ConnectionStrings:hospitalms", _database.ConnectionString);
            host.UseSetting(AdminSetupGate.SettingName, SetupPassword);
        });
        _web = new WebApplicationFactory<WebAuthController>().WithWebHostBuilder(host =>
        {
            host.UseEnvironment("Production");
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

    [PostgresFact]
    public async Task Patient_SignsUp_IsLinkedByTheFrontDesk_Books_Moves_AndCancels()
    {
        var record = await AddAsync(TestFixtures.CreatePatient(medicalRecordNumber: "MRN-1"));
        var doctor = await AddStaffAsync("dr.banda", UserRoles.Doctor);
        await AddStaffAsync("clerk", UserRoles.Receptionist);

        // Signing up leads to the page that asks who the person is; nothing else opens yet.
        var patient = Browser();
        var page = await patient.SubmitAsync("/auth/sign-up", "/auth/sign-up",
            ("Username", "jane"), ("Email", "jane@example.test"), ("Password", Password), ("Role", UserRoles.Admin));
        Assert.Contains("Connect your patient record", page);
        foreach (var url in new[] { "/dashboard", "/portal", "/portal/appointments", "/portal/prescriptions", "/portal/profile" })
            Assert.Contains("Connect your patient record", await patient.OpenAsync(url));

        page = await patient.SubmitAsync("/portal/link", "/portal/link",
            ("Form.FirstName", "Jane"), ("Form.LastName", "Doe"), ("Form.DateOfBirth", "1990-01-01"),
            ("Form.PhoneNumber", "0771234567"), ("Form.MedicalRecordNumber", "MRN-1"));
        Assert.Contains("We are checking your details", page);

        // The front desk compares and links.
        var clerk = await SignInAsync("clerk");
        page = await clerk.OpenAsync("/patient-links");
        var review = Regex.Match(page, "/patient-links/[0-9a-f-]{36}").Value;
        Assert.Contains("MRN matches", await clerk.OpenAsync(review));
        page = await clerk.SubmitAsync(review, $"{review}/approve", ("PatientId", record.Id.ToString()), ("IdentityChecked", "true"));
        Assert.Contains("The account is linked", page);

        // The same session now reaches the portal, the directory and booking.
        Assert.Contains("Jane Doe", await patient.OpenAsync("/portal"));
        page = await patient.OpenAsync("/portal/doctors");
        Assert.Contains("dr.banda", page);
        Assert.DoesNotContain("dr.banda@", page);

        var time = DateTime.UtcNow.Date.AddDays(2).AddHours(9);
        page = await patient.SubmitAsync("/portal/appointments", "/portal/book-appointment",
            ("DoctorUserId", doctor.Id.ToString()), ("ScheduledAtUtc", Iso(time)), ("DurationMinutes", "30"),
            ("Type", "General"), ("Reason", "Cough"));
        Assert.Contains("Appointment requested successfully", page);
        var booked = await SingleAppointmentAsync();
        Assert.Equal((record.Id, doctor.Id, time), (booked.PatientId, booked.DoctorUserId, booked.ScheduledAtUtc));

        // The same time again is refused, and the form keeps what was typed.
        page = await patient.SubmitAsync("/portal/appointments", "/portal/book-appointment",
            ("DoctorUserId", doctor.Id.ToString()), ("ScheduledAtUtc", Iso(time)), ("DurationMinutes", "45"),
            ("Type", "General"), ("Reason", "Still coughing"));
        Assert.Contains("You already have an appointment at that time", page);
        Assert.Contains("Still coughing", page);
        Assert.Contains("data-open=\"true\"", page);

        page = await patient.SubmitAsync("/portal/appointments", $"/portal/appointments/{booked.Id}/reschedule",
            ("ScheduledAtUtc", Iso(time.AddHours(3))));
        Assert.Contains("Appointment moved", page);
        Assert.Equal(time.AddHours(3), (await SingleAppointmentAsync()).ScheduledAtUtc);

        page = await patient.SubmitAsync("/portal/appointments", $"/portal/appointments/{booked.Id}/cancel", ("Reason", "Better"));
        Assert.Contains("Appointment cancelled", page);
        Assert.Contains("No upcoming appointments", page);
        Assert.Equal(AppointmentStatus.Cancelled, (await SingleAppointmentAsync()).Status);
    }

    [PostgresFact]
    public async Task Patient_CannotSeeOrChangeAnotherPatientsAppointments()
    {
        var doctor = await AddStaffAsync("dr.banda", UserRoles.Doctor);
        var (_, jane) = await AddPatientAccountAsync("jane", "Jane");
        var (john, _) = await AddPatientAccountAsync("john", "John");
        var theirs = TestFixtures.CreateAppointment(patientId: john.Id, doctorUserId: doctor.Id);
        theirs.Reason = "Private matter of John";
        theirs.ScheduledAtUtc = DateTime.UtcNow.Date.AddDays(2);
        await AddAsync(theirs);

        Assert.DoesNotContain("Private matter", await jane.OpenAsync("/portal/appointments"));
        foreach (var (change, field) in new[] { ("cancel", ("Reason", "x")), ("reschedule", ("ScheduledAtUtc", Iso(DateTime.UtcNow.AddDays(5)))) })
            Assert.Contains("Appointment not found", await jane.SubmitAsync("/portal/appointments", $"/portal/appointments/{theirs.Id}/{change}", field));

        // Naming another patient in the booking changes nothing.
        await jane.SubmitAsync("/portal/appointments", "/portal/book-appointment",
            ("DoctorUserId", doctor.Id.ToString()), ("ScheduledAtUtc", Iso(DateTime.UtcNow.Date.AddDays(4))), ("DurationMinutes", "30"),
            ("Type", "General"), ("PatientId", john.Id.ToString()));

        await using var context = _database.CreateContext();
        var appointments = await context.Appointments.AsNoTracking().ToListAsync();
        Assert.Equal(2, appointments.Count);
        Assert.Equal(theirs.Id, Assert.Single(appointments, a => a.PatientId == john.Id).Id);
        Assert.Equal(AppointmentStatus.Scheduled, appointments.Single(a => a.Id == theirs.Id).Status);

        // Staff pages stay closed.
        foreach (var url in new[] { $"/patients/{john.Id}", "/patients", "/patient-links", "/appointments" })
            Assert.NotEqual(HttpStatusCode.OK, await jane.StatusAsync(url));
    }

    [PostgresFact]
    public async Task DeclinedPatient_SeesTheReason_AndCanAskAgain()
    {
        await AddStaffAsync("clerk", UserRoles.Receptionist);
        var patient = Browser();
        await patient.SubmitAsync("/auth/sign-up", "/auth/sign-up", ("Username", "rudo"), ("Email", "r@example.test"), ("Password", Password));
        var details = new[]
        {
            ("Form.FirstName", "Rudo"), ("Form.LastName", "Moyo"), ("Form.DateOfBirth", "1985-05-05"), ("Form.PhoneNumber", "077")
        };
        await patient.SubmitAsync("/portal/link", "/portal/link", details);

        var clerk = await SignInAsync("clerk");
        var review = Regex.Match(await clerk.OpenAsync("/patient-links"), "/patient-links/[0-9a-f-]{36}").Value;
        await clerk.SubmitAsync(review, $"{review}/reject", ("Reason", "Bring your passport"));

        var page = await patient.OpenAsync("/portal/link");
        Assert.Contains("Bring your passport", page);
        Assert.Contains("value=\"Rudo\"", page);
        await patient.SubmitAsync("/portal/link", "/portal/link", details);

        // This time as a new patient, with a new record.
        review = Regex.Match(await clerk.OpenAsync("/patient-links"), "/patient-links/[0-9a-f-]{36}/?(?=\")").Value;
        await clerk.SubmitAsync(review, $"{review}/approve", ("NewMedicalRecordNumber", "MRN-NEW"), ("IdentityChecked", "true"));
        Assert.Contains("Rudo Moyo", await patient.OpenAsync("/portal"));
    }

    [PostgresFact]
    public async Task Operator_CreatesTheFirstAdmin_WhoAddsStaff()
    {
        var visitor = Browser();
        (string, string)[] account = [("Username", "boss"), ("Email", "boss@example.test"), ("Password", Password)];
        Assert.Contains("setup password is wrong", await visitor.SubmitAsync("/auth/register", "/auth/register", [.. account, ("setupToken", "guess")]));
        await visitor.SubmitAsync("/auth/register", "/auth/register", [.. account, ("setupToken", SetupPassword)]);

        var admin = await SignInAsync("boss");
        await admin.SubmitAsync("/auth/register", "/auth/register",
            ("Username", "nurse.one"), ("Email", "n@example.test"), ("Password", Password), ("Role", UserRoles.Nurse));

        // Setup is over: the page sends visitors to the login form.
        Assert.Contains("name=\"Password\"", await Browser().OpenAsync("/auth/register"));
        await using var context = _database.CreateContext();
        Assert.Equal([("boss", UserRoles.Admin), ("nurse.one", UserRoles.Nurse)],
            (await context.Users.OrderBy(u => u.Username).ToListAsync()).Select(u => (u.Username, u.Role)));
        await SignInAsync("nurse.one");
    }

    [PostgresFact]
    public async Task DeactivatedAccount_AndLogout_EndTheSession()
    {
        var (_, jane) = await AddPatientAccountAsync("jane", "Jane");
        await jane.SubmitAsync("/portal", "/auth/logout");
        Assert.Contains("Log in", await jane.OpenAsync("/portal"));

        jane = await SignInAsync("jane");
        await using (var context = _database.CreateContext())
            await context.Users.ExecuteUpdateAsync(u => u.SetProperty(x => x.IsActive, false));
        Assert.DoesNotContain("My Health Portal", await jane.OpenAsync("/portal"));
    }

    private static string Iso(DateTime utc) => utc.ToString("yyyy-MM-ddTHH:mm:ssZ");

    private async Task<T> AddAsync<T>(T entity) where T : class
    {
        _ = _api.Server; // starting the API creates the tables
        await using var context = _database.CreateContext();
        context.Add(entity);
        await context.SaveChangesAsync();
        return entity;
    }

    private Task<User> AddStaffAsync(string username, string role, Guid? patientId = null)
    {
        var user = TestFixtures.CreateUser(username: username, role: role);
        user.PasswordHash = PasswordHash;
        user.LinkedPatientId = patientId;
        return AddAsync(user);
    }

    private async Task<(Patient Record, PageBrowser Browser)> AddPatientAccountAsync(string username, string firstName)
    {
        var record = await AddAsync(TestFixtures.CreatePatient(firstName: firstName));
        await AddStaffAsync(username, UserRoles.Patient, record.Id);
        return (record, await SignInAsync(username));
    }

    private async Task<Appointment> SingleAppointmentAsync()
    {
        await using var context = _database.CreateContext();
        return await context.Appointments.AsNoTracking().SingleAsync();
    }

    private PageBrowser Browser() => new(_web.CreateClient(
        new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") })); // the session cookie is Secure

    private async Task<PageBrowser> SignInAsync(string username)
    {
        var browser = Browser();
        var page = await browser.SubmitAsync("/auth/login", "/auth/login", ("Username", username), ("Password", Password));
        Assert.DoesNotContain("Invalid username or password", page);
        return browser;
    }

    private sealed class PageBrowser(HttpClient client)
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
