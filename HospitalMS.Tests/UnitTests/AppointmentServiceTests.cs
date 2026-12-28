using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace HospitalMS.Tests.UnitTests;

public sealed class AppointmentServiceTests : IntegrationTestBase
{
    private AppointmentService _service = null!;

    protected override async Task SeedAsync(HospitalMS.Data.Persistence.HospitalDbContext context)
    {
        var patient = TestFixtures.CreatePatient();
        var doctor  = TestFixtures.CreateUser(role: "Doctor");
        await context.Patients.AddAsync(patient);
        await context.Users.AddAsync(doctor);
        await context.SaveChangesAsync();

        _seededPatientId = patient.Id;
        _seededDoctorId  = doctor.Id;
    }

    private Guid _seededPatientId;
    private Guid _seededDoctorId;

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        _service = TestFixtures.AppointmentService(Context);
    }

    [Theory]
    [InlineData(AppointmentStatus.Completed, true)]
    [InlineData(AppointmentStatus.InProgress, false)]
    public async Task PatchStatusAsync_ClosesTheEncounter_OnlyWhenCompleting(string status, bool closed)
    {
        var appointment = await _service.CreateAsync(new CreateAppointmentRequest(
            _seededPatientId, _seededDoctorId, DateTime.UtcNow));
        var own = TestFixtures.CreateEncounter(patientId: _seededPatientId, attendingDoctorId: _seededDoctorId, appointmentId: appointment.Id);
        var other = TestFixtures.CreateEncounter(patientId: _seededPatientId, attendingDoctorId: _seededDoctorId);
        Context.ClinicalEncounters.AddRange(own, other);
        await Context.SaveChangesAsync();

        await _service.PatchStatusAsync(appointment.Id, new PatchAppointmentStatusRequest(status));

        Assert.Equal(closed, own.IsClosed);
        Assert.Equal(closed, own.EndedAtUtc.HasValue);
        Assert.False(other.IsClosed);
    }

    [Fact]
    public async Task CreateAsync_ReturnsAppointmentWithPatientAndDoctorNames()
    {
        var request = new CreateAppointmentRequest(
            _seededPatientId,
            _seededDoctorId,
            DateTime.UtcNow.AddDays(1));

        var result = await _service.CreateAsync(request);

        Assert.NotEqual(Guid.Empty, result.Id);
        Assert.Equal("Jane Doe", result.PatientName);
        Assert.Equal(AppointmentStatus.Scheduled, result.Status);
    }

    [Fact]
    public async Task GetByIdAsync_ReturnsNull_WhenNotFound()
    {
        var result = await _service.GetByIdAsync(Guid.NewGuid());
        Assert.Null(result);
    }

    [Fact]
    public async Task CancelAsync_SetsStatusToCancelled()
    {
        using var ctx = CreateContext();
        var appt = TestFixtures.CreateAppointment(
            patientId: _seededPatientId,
            doctorUserId: _seededDoctorId);
        await ctx.Appointments.AddAsync(appt);
        await ctx.SaveChangesAsync();

        var svc = TestFixtures.AppointmentService(ctx);
        var result = await svc.CancelAsync(appt.Id, new CancelAppointmentRequest("Patient request"));

        Assert.Equal(AppointmentStatus.Cancelled, result.Status);
        Assert.Equal("Patient request", result.CancelledReason);
    }

    [Fact]
    public async Task UpdateAsync_ThrowsKeyNotFoundException_WhenNotFound()
    {
        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            _service.UpdateAsync(Guid.NewGuid(),
                new UpdateAppointmentRequest(DateTime.UtcNow.AddDays(2), 30, AppointmentType.General, null, null)));
    }

    [Fact]
    public async Task GetAllAsync_FiltersByPatientId()
    {
        using var ctx = CreateContext();
        var otherPatient = TestFixtures.CreateUser(role: "Patient");
        await ctx.Users.AddAsync(otherPatient);

        var appt1 = TestFixtures.CreateAppointment(patientId: _seededPatientId, doctorUserId: _seededDoctorId);
        var appt2 = TestFixtures.CreateAppointment(patientId: Guid.NewGuid(), doctorUserId: _seededDoctorId);
        await ctx.Appointments.AddRangeAsync(appt1, appt2);
        await ctx.SaveChangesAsync();

        var svc = TestFixtures.AppointmentService(ctx);
        var result = await svc.GetAllAsync(patientId: _seededPatientId);

        Assert.All(result, a => Assert.Equal(_seededPatientId, a.PatientId));
    }

    private async Task<Guid> SeedAppointmentAsync(string status = AppointmentStatus.Scheduled, DateTime? at = null, Guid? patientId = null, Guid? doctorId = null)
    {
        using var ctx = CreateContext();
        var appt = TestFixtures.CreateAppointment(patientId: patientId ?? _seededPatientId, doctorUserId: doctorId ?? _seededDoctorId);
        appt.Status = status;
        appt.ScheduledAtUtc = at ?? appt.ScheduledAtUtc;
        await ctx.Appointments.AddAsync(appt);
        await ctx.SaveChangesAsync();
        return appt.Id;
    }

    [Theory]
    [InlineData(AppointmentStatus.Confirmed)]
    [InlineData(AppointmentStatus.Completed)]
    [InlineData(AppointmentStatus.NoShow)]
    public async Task PatchStatusAsync_SetsValidStatus(string status)
    {
        var id = await SeedAppointmentAsync(at: DateTime.UtcNow.AddHours(-1)); // only a started appointment can be missed

        var result = await TestFixtures.AppointmentService(CreateContext())
            .PatchStatusAsync(id, new PatchAppointmentStatusRequest(status));

        Assert.Equal(status, result.Status);
    }

    [Fact]
    public async Task PatchStatusAsync_RejectsUnknownStatus()
    {
        var id = await SeedAppointmentAsync();

        await Assert.ThrowsAsync<ArgumentException>(() =>
            TestFixtures.AppointmentService(CreateContext()).PatchStatusAsync(id, new PatchAppointmentStatusRequest("Finished")));
    }

    [Fact]
    public async Task PatchStatusAsync_RejectsCancelled_SoReasonIsCapturedViaCancel()
    {
        var id = await SeedAppointmentAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            TestFixtures.AppointmentService(CreateContext()).PatchStatusAsync(id, new PatchAppointmentStatusRequest(AppointmentStatus.Cancelled)));
    }

    [Fact]
    public async Task PatchStatusAsync_CannotChangeCancelledAppointment()
    {
        var id = await SeedAppointmentAsync(AppointmentStatus.Cancelled);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            TestFixtures.AppointmentService(CreateContext()).PatchStatusAsync(id, new PatchAppointmentStatusRequest(AppointmentStatus.Completed)));
    }

    private static readonly DateTime Later = DateTime.UtcNow.Date.AddDays(3).AddHours(9);

    private CreateAppointmentRequest Request(DateTime? at = null, int minutes = 30, string type = AppointmentType.General) =>
        new(_seededPatientId, _seededDoctorId, at ?? Later, minutes, type);

    private async Task<Appointment> SavedAsync(Guid id) => await CreateContext().Appointments.SingleAsync(a => a.Id == id);

    [Fact]
    public async Task CreateAsync_RefusesBadRequests()
    {
        foreach (var request in new[]
        {
            Request(DateTime.UtcNow.AddMinutes(-30)),
            Request(DateTime.UtcNow.AddYears(3)),
            Request(minutes: 4),
            Request(minutes: 481),
            Request(type: "Party"),
            Request() with { DoctorUserId = Guid.NewGuid() },
            Request() with { PatientId = Guid.NewGuid() },
            Request() with { Reason = new string('x', 501) },
            Request() with { Notes = new string('x', 2001) }
        })
            await Assert.ThrowsAsync<ArgumentException>(() => TestFixtures.AppointmentService(CreateContext()).CreateAsync(request));
        Assert.Empty(CreateContext().Appointments);
    }

    [Fact]
    public async Task CreateAsync_AcceptsAWalkInThatJustStarted() =>
        Assert.NotNull(await _service.CreateAsync(Request(DateTime.UtcNow.AddMinutes(-5))));

    [Fact]
    public async Task CreateAsync_ConvertsATimeWithAnOffset()
    {
        var local = new DateTimeOffset(Later).ToOffset(TimeSpan.FromHours(2)).LocalDateTime;
        var created = await _service.CreateAsync(Request(local));
        Assert.Equal(Later, (await SavedAsync(created.Id)).ScheduledAtUtc);
    }

    [Theory]
    [InlineData(-29, false)]
    [InlineData(29, false)]
    [InlineData(-30, true)]
    [InlineData(30, true)]
    public async Task CreateAsync_DoesNotBookADoctorTwice(int minutesAfter, bool free)
    {
        await SeedAppointmentAsync(at: Later, patientId: Guid.NewGuid());
        var booking = () => _service.CreateAsync(Request(Later.AddMinutes(minutesAfter)));
        if (free) Assert.NotNull(await booking());
        else await Assert.ThrowsAsync<InvalidOperationException>(booking);
    }

    [Theory]
    [InlineData(AppointmentStatus.Scheduled, false)]
    [InlineData(AppointmentStatus.WaitingForDoctor, false)]
    [InlineData(AppointmentStatus.Completed, true)]
    [InlineData(AppointmentStatus.Cancelled, true)]
    [InlineData(AppointmentStatus.NoShow, true)]
    public async Task CreateAsync_DoesNotBookAPatientTwice_WhileTheOtherVisitIsOpen(string status, bool free)
    {
        await SeedAppointmentAsync(status, Later, doctorId: Guid.NewGuid());
        var booking = () => _service.CreateAsync(Request());
        if (free) Assert.NotNull(await booking());
        else Assert.Contains("patient already has", (await Assert.ThrowsAsync<InvalidOperationException>(booking)).Message);
    }

    [Fact]
    public async Task UpdateAsync_ChecksTheNewTime_ButNotTheOldOne()
    {
        await SeedAppointmentAsync(at: Later.AddHours(2), patientId: Guid.NewGuid());
        var id = await SeedAppointmentAsync(at: Later);
        UpdateAppointmentRequest To(DateTime at) => new(at, 30, AppointmentType.General, "Changed", null);

        await Assert.ThrowsAsync<InvalidOperationException>(() => TestFixtures.AppointmentService(CreateContext()).UpdateAsync(id, To(Later.AddHours(2))));
        await Assert.ThrowsAsync<ArgumentException>(() => TestFixtures.AppointmentService(CreateContext()).UpdateAsync(id, To(DateTime.UtcNow.AddDays(-1))));
        Assert.Equal(Later, (await SavedAsync(id)).ScheduledAtUtc);
        await TestFixtures.AppointmentService(CreateContext()).UpdateAsync(id, To(Later.AddMinutes(15))); // overlaps only itself
        Assert.Equal(Later.AddMinutes(15), (await SavedAsync(id)).ScheduledAtUtc);

        // The notes of a visit that is over can be corrected, its time cannot change.
        var past = DateTime.UtcNow.AddDays(-2);
        var done = await SeedAppointmentAsync(AppointmentStatus.Completed, past);
        await TestFixtures.AppointmentService(CreateContext()).UpdateAsync(done, To(past.AddSeconds(-past.Second)));
        Assert.Equal(("Changed", past), ((await SavedAsync(done)).Reason, (await SavedAsync(done)).ScheduledAtUtc));
        await Assert.ThrowsAsync<InvalidOperationException>(() => TestFixtures.AppointmentService(CreateContext()).UpdateAsync(done, To(Later.AddDays(1))));
    }

    [Theory]
    [InlineData(AppointmentStatus.CheckedIn, true)]
    [InlineData(AppointmentStatus.Completed, false)]
    [InlineData(AppointmentStatus.Cancelled, false)]
    [InlineData(AppointmentStatus.NoShow, false)]
    public async Task CancelAsync_IsOnlyForAnOpenVisit(string status, bool allowed)
    {
        var id = await SeedAppointmentAsync(status);
        var cancel = () => _service.CancelAsync(id, new CancelAppointmentRequest("x"));
        if (allowed) Assert.Equal(AppointmentStatus.Cancelled, (await cancel()).Status);
        else await Assert.ThrowsAsync<InvalidOperationException>(cancel);
    }

    [Fact]
    public async Task PatchStatusAsync_FollowsAVisitFromBookingToCompletion()
    {
        var id = await SeedAppointmentAsync(at: DateTime.UtcNow);
        foreach (var status in new[]
        {
            AppointmentStatus.Confirmed, AppointmentStatus.CheckedIn, AppointmentStatus.InTriage,
            AppointmentStatus.WaitingForDoctor, AppointmentStatus.InProgress, AppointmentStatus.InProgress, AppointmentStatus.Completed
        })
            Assert.Equal(status, (await _service.PatchStatusAsync(id, new(status))).Status);
        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.PatchStatusAsync(id, new(AppointmentStatus.InProgress)));
    }

    [Theory]
    [InlineData(AppointmentStatus.NoShow)]
    [InlineData(AppointmentStatus.CheckedIn)]
    [InlineData(AppointmentStatus.InTriage)]
    public async Task PatchStatusAsync_RefusesWhatCannotHaveHappenedYet(string status)
    {
        var id = await SeedAppointmentAsync(at: DateTime.UtcNow.AddDays(2));
        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.PatchStatusAsync(id, new(status)));
    }

    [Fact]
    public async Task PatchStatusAsync_DoesNotRestoreAMissedVisit_WhoseTimeWasGivenAway()
    {
        var time = DateTime.UtcNow.AddMinutes(-10);
        var id = await SeedAppointmentAsync(AppointmentStatus.NoShow, time);
        var other = await SeedAppointmentAsync(at: time);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            TestFixtures.AppointmentService(CreateContext()).PatchStatusAsync(id, new(AppointmentStatus.Scheduled)));

        await _service.CancelAsync(other, new(null));
        Assert.Equal(AppointmentStatus.Scheduled, (await _service.PatchStatusAsync(id, new(AppointmentStatus.Scheduled))).Status);
    }

    [Theory]
    [InlineData(AppointmentStatus.Scheduled, 0, AppointmentStatus.WaitingForDoctor)]
    [InlineData(AppointmentStatus.InTriage, 0, AppointmentStatus.WaitingForDoctor)]
    [InlineData(AppointmentStatus.InProgress, 0, AppointmentStatus.InProgress)]
    [InlineData(AppointmentStatus.Completed, 0, AppointmentStatus.Completed)]
    [InlineData(AppointmentStatus.Scheduled, 2, AppointmentStatus.Scheduled)] // not here yet
    public async Task RecordVitalsAsync_SendsThePatientToTheDoctor(string before, int daysAhead, string after)
    {
        var id = await SeedAppointmentAsync(before, DateTime.UtcNow.AddDays(daysAhead));
        await _service.RecordVitalsAsync(id, _seededDoctorId, new RecordAppointmentVitalsRequest(HeartRateBpm: 70));
        Assert.Equal(after, (await SavedAsync(id)).Status);
    }

    [Fact]
    public async Task RecordVitalsAsync_RefusesACancelledVisit()
    {
        var id = await SeedAppointmentAsync(AppointmentStatus.Cancelled);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.RecordVitalsAsync(id, _seededDoctorId, new RecordAppointmentVitalsRequest(HeartRateBpm: 70)));
    }
}
