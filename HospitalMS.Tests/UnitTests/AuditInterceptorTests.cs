using System.Net;
using System.Security.Claims;
using HospitalMS.Business.Models;
using HospitalMS.Business.Repositories;
using HospitalMS.Business.Services;
using HospitalMS.Common.Audit;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Constants;
using HospitalMS.Data.Persistence;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace HospitalMS.Tests.UnitTests;

/// <summary>
/// The audit interceptor, wired up as the app wires it: entity changes become AuditEntries rows in
/// the same save, attributed to the signed-in user, with sensitive values redacted everywhere.
/// </summary>
public sealed class AuditInterceptorTests : IDisposable
{
    private static readonly IOptions<JwtSettings> JwtOptions = Options.Create(new JwtSettings
    {
        Secret = "IntegrationTestJwtSecretKeyLongEnough12345",
        Issuer = "HospitalMS.Tests",
        Audience = "HospitalMS.TestClients",
        ExpiryMinutes = 30
    });

    private readonly Guid _actorId = Guid.NewGuid();
    private readonly CapturingLogger<AuditLogger> _log = new();
    private readonly HttpContextAccessor _httpContextAccessor = new();
    private readonly DbContextOptions<HospitalDbContext> _options;
    private readonly HospitalDbContext _context;

    public AuditInterceptorTests()
    {
        _httpContextAccessor.HttpContext = CreateSignedInRequest(_actorId, "admin.audit", "10.1.2.3");
        _options = CreateOptions(new AuditInterceptor(new AuditLogger(_log, _httpContextAccessor), _httpContextAccessor));
        _context = new HospitalDbContext(_options);
    }

    public void Dispose() => _context.Dispose();

    [Fact]
    public async Task CreatingPatient_AddsAuditEntry_VisibleThroughAuditService()
    {
        var patients = new PatientService(new EfRepository<Patient>(_context));

        var patient = await patients.CreateAsync(NewPatientRequest());

        var page = await new AuditService(_context).GetEntriesPageAsync(new AuditEntryFilter(), new PageRequest());
        var entry = Assert.Single(page.Items);
        Assert.Equal(nameof(Patient), entry.EntityType);
        Assert.Equal(patient.Id, entry.EntityId);
        Assert.Equal(AuditAction.Created, entry.Action);
        Assert.Equal(_actorId, entry.PerformedByUserId);
        Assert.Equal("admin.audit", entry.PerformedByUsername);
        Assert.Equal("10.1.2.3", entry.IpAddress);
        Assert.Contains("\"FirstName\":\"Ada\"", entry.Details);
        Assert.True(entry.PerformedAtUtc > DateTime.UtcNow.AddMinutes(-1));
    }

    [Fact]
    public async Task UpdatingPatient_AddsUpdatedEntry_WithOnlyChangedFields()
    {
        var patients = new PatientService(new EfRepository<Patient>(_context));
        var patient = await patients.CreateAsync(NewPatientRequest());

        await patients.UpdateAsync(patient.Id, new UpdatePatientRequest(
            "Ada", "Byron", patient.DateOfBirth, patient.Email ?? "ada@example.test"));

        var entries = await new AuditService(_context).GetEntriesByEntityAsync(nameof(Patient), patient.Id);
        var updated = Assert.Single(entries, e => e.Action == AuditAction.Updated);
        Assert.Contains("\"LastName\":{\"From\":\"Lovelace\",\"To\":\"Byron\"}", updated.Details);
        Assert.DoesNotContain("FirstName", updated.Details);
        Assert.Single(entries, e => e.Action == AuditAction.Created);
    }

    [Fact]
    public async Task AuditEntriesAreNotThemselvesAudited()
    {
        await new AuditService(_context).LogAsync(new CreateAuditEntryRequest("User", AuditAction.LoggedIn));
        _context.Patients.Add(TestFixtures.CreatePatient());
        await _context.SaveChangesAsync();

        Assert.Equal(2, await _context.AuditEntries.CountAsync());
        Assert.DoesNotContain(await _context.AuditEntries.ToListAsync(), e => e.EntityType == nameof(AuditEntry));
    }

    [Fact]
    public async Task UserChanges_NeverExposePasswordHashOrLockoutState()
    {
        var users = new UserService(
            new EfRepository<User>(_context), _context, new PasswordHasher(), new JwtTokenProvider(JwtOptions), JwtOptions);

        await users.RegisterAsync(new RegisterRequest("nurse.audit", "nurse@example.test", "Secure!Pass1", UserRoles.Nurse));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => users.LoginAsync(new LoginRequest("nurse.audit", "wrong-password")));

        var user = await _context.Users.AsNoTracking().SingleAsync(u => u.Username == "nurse.audit");
        Assert.Equal(1, user.FailedLoginCount); // the failed sign-in was saved, so it was audited

        // A direct hash change (password reset) must not leak either the old or the new hash.
        var tracked = await _context.Users.SingleAsync(u => u.Id == user.Id);
        var oldHash = tracked.PasswordHash;
        tracked.PasswordHash = new PasswordHasher().HashPassword("Another!Pass2");
        var newHash = tracked.PasswordHash;
        await _context.SaveChangesAsync();

        var details = await _context.AuditEntries
            .Where(e => e.EntityType == nameof(User))
            .Select(e => e.Details!)
            .ToListAsync();
        Assert.Equal(3, details.Count); // registration, failed sign-in, hash change
        Assert.All(details, d =>
        {
            Assert.DoesNotContain(oldHash, d);
            Assert.DoesNotContain(newHash, d);
            Assert.DoesNotContain("$2", d); // no bcrypt hash of any kind
            Assert.DoesNotContain("Version", d);
        });
        Assert.Contains(details, d => d.Contains("\"PasswordHash\":\"***\""));
        Assert.Contains(details, d => d.Contains("\"FailedLoginCount\":{\"From\":\"***\",\"To\":\"***\"}"));
        Assert.Contains(details, d => d.Contains("\"PasswordHash\":{\"From\":\"***\",\"To\":\"***\"}"));

        Assert.NotEmpty(_log.Messages);
        Assert.All(_log.Messages, m =>
        {
            Assert.DoesNotContain(oldHash, m);
            Assert.DoesNotContain(newHash, m);
            Assert.DoesNotContain("$2", m);
        });
    }

    [Fact]
    public async Task LogLine_HasChangedFieldNamesButNoValues()
    {
        await new PatientService(new EfRepository<Patient>(_context)).CreateAsync(NewPatientRequest(allergies: "Penicillin"));

        var line = Assert.Single(_log.Messages);
        Assert.Contains("Resource=Patient", line);
        Assert.Contains("Allergies", line);
        Assert.DoesNotContain("Penicillin", line);
        Assert.DoesNotContain("Lovelace", line);
    }

    [Fact]
    public async Task FailedSave_DropsItsAuditRows_AndKeepsErrorTranslation()
    {
        // Updating a row that isn't there fails inside the save, as a lost concurrent update does.
        var ghost = TestFixtures.CreatePatient();
        _context.Patients.Attach(ghost).State = EntityState.Modified;

        await Assert.ThrowsAsync<ConcurrentUpdateException>(() => _context.SaveChangesAsync());
        Assert.Empty(_context.ChangeTracker.Entries<AuditEntry>());
        Assert.Empty(_log.Messages); // nothing was saved, so nothing is logged as done

        // The caller recovers and saves again: only the change that was actually saved is audited.
        _context.Entry(ghost).State = EntityState.Detached;
        var real = TestFixtures.CreatePatient();
        _context.Patients.Add(real);
        await _context.SaveChangesAsync();

        // (The InMemory provider is not transactional, so it may keep the failed save's row; PostgreSQL
        // rolls the whole save back. Either way the retry must not insert the failed save's row again.)
        var entries = await _context.AuditEntries.AsNoTracking().ToListAsync();
        Assert.Single(entries, e => e.EntityId == real.Id);
        Assert.True(entries.Count(e => e.EntityId == ghost.Id) <= 1);
        Assert.Single(_log.Messages);
    }

    [Fact]
    public async Task OverlongDetails_AreTruncatedToFitTheColumn()
    {
        var patient = TestFixtures.CreatePatient();
        patient.Notes = new string('n', 3000);
        _context.Patients.Add(patient);

        await _context.SaveChangesAsync();

        var entry = await _context.AuditEntries.SingleAsync();
        Assert.Equal(2000, entry.Details!.Length);
    }

    [Fact]
    public async Task WithoutHttpContext_EntryIsStillWritten_Unattributed()
    {
        _httpContextAccessor.HttpContext = null;
        _context.Patients.Add(TestFixtures.CreatePatient());

        await _context.SaveChangesAsync();

        var entry = await _context.AuditEntries.SingleAsync();
        Assert.Null(entry.PerformedByUserId);
        Assert.Null(entry.PerformedByUsername);
        Assert.Null(entry.IpAddress);
    }

    private static DbContextOptions<HospitalDbContext> CreateOptions(params IInterceptor[] interceptors) =>
        new DbContextOptionsBuilder<HospitalDbContext>()
            .UseInMemoryDatabase(TestFixtures.CreateDatabaseName())
            .AddInterceptors(interceptors)
            .Options;

    private static CreatePatientRequest NewPatientRequest(string? allergies = null) => new(
        $"MRN-{Guid.NewGuid():N}"[..16], "Ada", "Lovelace", new DateTime(1985, 12, 10), "ada@example.test",
        Allergies: allergies);

    private static DefaultHttpContext CreateSignedInRequest(Guid userId, string username, string ip)
    {
        var httpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim(ClaimTypes.NameIdentifier, userId.ToString()), new Claim(ClaimTypes.Name, username)],
                authenticationType: "Test"))
        };
        httpContext.Connection.RemoteIpAddress = IPAddress.Parse(ip);
        httpContext.Request.Method = "POST";
        httpContext.Request.Path = "/patients";
        return httpContext;
    }

    private sealed class CapturingLogger<T> : ILogger<T>
    {
        public List<string> Messages { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) => Messages.Add(formatter(state, exception));
    }
}
