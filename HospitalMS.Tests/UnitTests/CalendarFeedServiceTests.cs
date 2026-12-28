using HospitalMS.Business.Services;
using HospitalMS.Data.Persistence;
using HospitalMS.Data.Persistence.Entities;

namespace HospitalMS.Tests.UnitTests;

public sealed class CalendarFeedServiceTests : IntegrationTestBase
{
    private readonly User _doctor = TestFixtures.CreateUser(role: "Doctor");
    private readonly Dictionary<string, Appointment> _appointments = [];
    private CalendarFeedService _service = null!;

    protected override async Task SeedAsync(HospitalDbContext context)
    {
        var patient = TestFixtures.CreatePatient();
        var other = TestFixtures.CreateUser(role: "Doctor", username: "other");
        context.Patients.Add(patient);
        context.Users.AddRange(_doctor, other);

        Add("upcoming", _doctor, 1);
        Add("recent", _doctor, -5, AppointmentStatus.Completed);
        Add("old", _doctor, -60, AppointmentStatus.Completed);
        Add("cancelled", _doctor, 2, AppointmentStatus.Cancelled);
        Add("someone else's", other, 1);
        await context.SaveChangesAsync();

        void Add(string name, User doctor, int days, string status = AppointmentStatus.Scheduled)
        {
            var appointment = TestFixtures.CreateAppointment(patientId: patient.Id, doctorUserId: doctor.Id, status: status);
            appointment.ScheduledAtUtc = DateTime.UtcNow.AddDays(days);
            context.Appointments.Add(_appointments[name] = appointment);
        }
    }

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        _service = new CalendarFeedService(Context, TestFixtures.AppointmentService(Context));
    }

    [Fact]
    public async Task GetFeedAsync_ListsTheDoctorsOwnCurrentAppointments()
    {
        var feed = await _service.GetFeedAsync(await _service.CreateTokenAsync(_doctor.Id));

        Assert.NotNull(feed);
        var listed = _appointments.Where(a => feed.Contains($"UID:{a.Value.Id}@")).Select(a => a.Key).Order();
        Assert.Equal(["recent", "upcoming"], listed);
        Assert.DoesNotContain("Jane", feed);
        Assert.DoesNotContain("Routine checkup", feed);
    }

    [Fact]
    public async Task CreateTokenAsync_StoresOnlyAHash_AndFitsTheFeedAddress()
    {
        var token = await _service.CreateTokenAsync(_doctor.Id);

        // The web route and the nginx exemption in deploy.sh both expect this shape.
        Assert.Matches("^[A-Za-z0-9_-]{43}$", token);
        Assert.NotNull(_doctor.CalendarFeedTokenHash);
        Assert.NotEqual(token, _doctor.CalendarFeedTokenHash);
    }

    [Fact]
    public async Task ReplacingOrDisabling_StopsTheOldToken()
    {
        var first = await _service.CreateTokenAsync(_doctor.Id);
        var second = await _service.CreateTokenAsync(_doctor.Id);
        Assert.Null(await _service.GetFeedAsync(first));
        Assert.NotNull(await _service.GetFeedAsync(second));

        await _service.DisableAsync(_doctor.Id);
        Assert.Null(await _service.GetFeedAsync(second));
        Assert.False(await _service.IsEnabledAsync(_doctor.Id));
    }

    [Theory]
    [InlineData(false, "Doctor")]
    [InlineData(true, "Nurse")]
    public async Task GetFeedAsync_IsRefused_OnceTheUserIsNoLongerAnActiveDoctor(bool active, string role)
    {
        var token = await _service.CreateTokenAsync(_doctor.Id);
        _doctor.IsActive = active;
        _doctor.Role = role;
        await Context.SaveChangesAsync();

        Assert.Null(await _service.GetFeedAsync(token));
    }
}
