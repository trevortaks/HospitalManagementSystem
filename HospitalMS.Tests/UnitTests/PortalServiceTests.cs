using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace HospitalMS.Tests.UnitTests;

public sealed class PortalServiceTests : IntegrationTestBase
{
    private PortalService _service = null!;
    private Guid _userId;
    private Guid _patientId;
    private Guid _doctorId;
    private Guid _medicationId;

    protected override async Task SeedAsync(HospitalMS.Data.Persistence.HospitalDbContext context)
    {
        var patient = TestFixtures.CreatePatient();
        var doctor  = TestFixtures.CreateUser(role: "Doctor");
        var med     = TestFixtures.CreateMedication();

        // Patient user linked to the patient record
        var patientUser = TestFixtures.CreateUser(role: "Patient");
        patientUser.LinkedPatientId = patient.Id;

        await context.Patients.AddAsync(patient);
        await context.Users.AddRangeAsync(doctor, patientUser);
        await context.Medications.AddAsync(med);
        await context.SaveChangesAsync();

        _userId     = patientUser.Id;
        _patientId  = patient.Id;
        _doctorId   = doctor.Id;
        _medicationId = med.Id;
    }

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        _service = TestServices.Portal(Context);
    }

    [Fact]
    public async Task GetProfileAsync_ReturnsProfile_WhenLinked()
    {
        var result = await _service.GetProfileAsync(_userId);

        Assert.NotNull(result);
        Assert.Equal(_patientId, result.PatientId);
        Assert.Equal("Jane", result.FirstName);
    }

    [Fact]
    public async Task GetProfileAsync_ReturnsNull_WhenNoLinkedPatient()
    {
        using var ctx = CreateContext();
        var unlinkedUser = TestFixtures.CreateUser(role: "Patient");
        await ctx.Users.AddAsync(unlinkedUser);
        await ctx.SaveChangesAsync();

        var svc = TestServices.Portal(ctx);
        var result = await svc.GetProfileAsync(unlinkedUser.Id);

        Assert.Null(result);
    }

    [Fact]
    public async Task UpdateProfileAsync_UpdatesDemographics()
    {
        using var ctx = CreateContext();
        var svc = TestServices.Portal(ctx);

        var request = new UpdatePortalProfileRequest(
            "+263771234567", "Female", "O+",
            "1 Main St", "Harare", "00263", "Zimbabwe",
            "Jane Sr", "+263771000000");

        var result = await svc.UpdateProfileAsync(_userId, request);

        Assert.NotNull(result);
        Assert.Equal("+263771234567", result.PhoneNumber);
        Assert.Equal("O+", result.BloodGroup);
        Assert.Equal("Zimbabwe", result.Country);
    }

    [Fact]
    public async Task GetDashboardAsync_ReturnsDashboard_WithCounts()
    {
        using var ctx = CreateContext();
        var encounter = TestFixtures.CreateEncounter(patientId: _patientId, attendingDoctorId: _doctorId);
        var appt = TestFixtures.CreateAppointment(patientId: _patientId, doctorUserId: _doctorId);
        appt.ScheduledAtUtc = DateTime.UtcNow.AddDays(2);
        var rx = TestFixtures.CreatePrescription(
            patientId: _patientId, encounterId: encounter.Id,
            prescribedByUserId: _doctorId, medicationId: _medicationId);

        await ctx.ClinicalEncounters.AddAsync(encounter);
        await ctx.Appointments.AddAsync(appt);
        await ctx.Prescriptions.AddAsync(rx);
        await ctx.SaveChangesAsync();

        var svc = TestServices.Portal(ctx);
        var result = await svc.GetDashboardAsync(_userId);

        Assert.NotNull(result);
        Assert.Equal("Jane", result.Profile.FirstName);
        Assert.Equal(1, result.TotalEncounters);
        Assert.Single(result.UpcomingAppointments);
        Assert.Single(result.ActivePrescriptions);
    }

    [Fact]
    public async Task GetAppointmentsAsync_ReturnsOnlyPatientAppointments()
    {
        using var ctx = CreateContext();
        var myAppt    = TestFixtures.CreateAppointment(patientId: _patientId, doctorUserId: _doctorId);
        var otherAppt = TestFixtures.CreateAppointment(patientId: Guid.NewGuid(), doctorUserId: _doctorId);
        await ctx.Appointments.AddRangeAsync(myAppt, otherAppt);
        await ctx.SaveChangesAsync();

        var svc = TestServices.Portal(ctx);
        var result = await svc.GetAppointmentsAsync(_userId);

        Assert.NotNull(result);
        Assert.Single(result);
    }

    [Fact]
    public async Task GetPrescriptionsAsync_ReturnsOnlyPatientPrescriptions()
    {
        using var ctx = CreateContext();
        var enc = TestFixtures.CreateEncounter(patientId: _patientId, attendingDoctorId: _doctorId);
        await ctx.ClinicalEncounters.AddAsync(enc);

        var myRx    = TestFixtures.CreatePrescription(patientId: _patientId, encounterId: enc.Id, prescribedByUserId: _doctorId, medicationId: _medicationId);
        var otherRx = TestFixtures.CreatePrescription(patientId: Guid.NewGuid(), encounterId: enc.Id, prescribedByUserId: _doctorId, medicationId: _medicationId);
        await ctx.Prescriptions.AddRangeAsync(myRx, otherRx);
        await ctx.SaveChangesAsync();

        var svc = TestServices.Portal(ctx);
        var result = await svc.GetPrescriptionsAsync(_userId);

        Assert.NotNull(result);
        Assert.Single(result);
    }

    [Fact]
    public async Task GetEncountersAsync_ReturnsOnlyPatientEncounters()
    {
        using var ctx = CreateContext();
        var myEnc    = TestFixtures.CreateEncounter(patientId: _patientId, attendingDoctorId: _doctorId);
        var otherEnc = TestFixtures.CreateEncounter(patientId: Guid.NewGuid(), attendingDoctorId: _doctorId);
        await ctx.ClinicalEncounters.AddRangeAsync(myEnc, otherEnc);
        await ctx.SaveChangesAsync();

        var svc = TestServices.Portal(ctx);
        var result = await svc.GetEncountersAsync(_userId);

        Assert.NotNull(result);
        Assert.Single(result);
    }

    [Fact]
    public async Task LogSessionAsync_CreatesSessionRecord()
    {
        using var ctx = CreateContext();
        var svc = TestServices.Portal(ctx);

        await svc.LogSessionAsync(_userId, new LogPortalSessionRequest("10.0.0.1", "Mozilla/5.0"));

        var session = await ctx.PatientPortalSessions
            .FirstOrDefaultAsync(s => s.UserId == _userId && s.PatientId == _patientId);
        Assert.NotNull(session);
        Assert.Equal("10.0.0.1", session.IpAddress);
    }

    [Fact]
    public async Task BookAppointmentAsync_BooksForTheSignedInPatient()
    {
        using var ctx = CreateContext();
        var id = await TestServices.Portal(ctx).BookAppointmentAsync(
            _userId, new BookPortalAppointmentRequest(_doctorId, DateTime.UtcNow.AddDays(1), Reason: "Cough"));

        var appointment = await ctx.Appointments.SingleAsync(a => a.Id == id);
        Assert.Equal(_patientId, appointment.PatientId);
        Assert.Equal(_doctorId, appointment.DoctorUserId);
    }

    [Fact]
    public async Task BookAppointmentAsync_ReturnsNull_WhenAccountHasNoPatientRecord()
    {
        using var ctx = CreateContext();
        Assert.Null(await TestServices.Portal(ctx).BookAppointmentAsync(
            _doctorId, new BookPortalAppointmentRequest(_doctorId, DateTime.UtcNow.AddDays(1))));
    }

    [Fact]
    public async Task BookAppointmentAsync_RefusesPastTimesBadDurationsAndNonDoctors()
    {
        using var ctx = CreateContext();
        var svc = TestServices.Portal(ctx);
        var tomorrow = DateTime.UtcNow.AddDays(1);

        await Assert.ThrowsAsync<ArgumentException>(() => svc.BookAppointmentAsync(_userId, new(_doctorId, DateTime.UtcNow.AddDays(-1))));
        await Assert.ThrowsAsync<ArgumentException>(() => svc.BookAppointmentAsync(_userId, new(_doctorId, tomorrow, 0)));
        await Assert.ThrowsAsync<ArgumentException>(() => svc.BookAppointmentAsync(_userId, new(_userId, tomorrow)));
    }

    [Fact]
    public async Task ListsAreNull_WhenAccountHasNoPatientRecord()
    {
        Assert.Null(await _service.GetAppointmentsAsync(_doctorId));
        Assert.Null(await _service.GetEncountersAsync(_doctorId));
        Assert.Null(await _service.GetPrescriptionsAsync(_doctorId));
    }

    [Fact]
    public async Task LogSessionAsync_DoesNothing_WhenAccountHasNoPatientRecord()
    {
        await _service.LogSessionAsync(_doctorId, new LogPortalSessionRequest("10.0.0.1", "Mozilla/5.0"));
        Assert.Empty(CreateContext().PatientPortalSessions);
    }

    [Fact]
    public async Task GetDoctorsAsync_ListsActiveDoctorsOnly()
    {
        var named = TestFixtures.CreateUser(role: "Doctor");
        (named.FirstName, named.LastName, named.Specialization) = ("Ada", "Banda", "Cardiology");
        var gone = TestFixtures.CreateUser(role: "Doctor");
        gone.IsActive = false;
        Context.Users.AddRange(named, gone, TestFixtures.CreateUser(role: "Nurse"));
        await Context.SaveChangesAsync();

        var doctors = await _service.GetDoctorsAsync();
        Assert.Equal(new[] { _doctorId, named.Id }.Order(), doctors.Select(d => d.Id).Order());
        Assert.Contains(new PortalDoctorResponse(named.Id, "Ada Banda", "Cardiology"), doctors);
    }

    private static DateTime Tomorrow => DateTime.UtcNow.Date.AddDays(1).AddHours(10);

    private async Task<Appointment> AddAppointmentAsync(
        DateTime at, Guid? patientId = null, Guid? doctorId = null, string status = AppointmentStatus.Scheduled)
    {
        var appointment = TestFixtures.CreateAppointment(patientId: patientId ?? _patientId, doctorUserId: doctorId ?? _doctorId, status: status);
        appointment.ScheduledAtUtc = at;
        Context.Appointments.Add(appointment);
        await Context.SaveChangesAsync();
        return appointment;
    }

    [Theory]
    [InlineData(-29, false)] // ends inside the existing one
    [InlineData(0, false)]
    [InlineData(29, false)]
    [InlineData(-30, true)] // ends as it starts
    [InlineData(30, true)]
    public async Task BookAppointmentAsync_RefusesATimeWhenTheDoctorIsBusy(int minutesAfter, bool free)
    {
        await AddAppointmentAsync(Tomorrow, patientId: Guid.NewGuid());
        var booking = () => _service.BookAppointmentAsync(_userId, new(_doctorId, Tomorrow.AddMinutes(minutesAfter)));

        if (free) Assert.NotNull(await booking());
        else await Assert.ThrowsAsync<InvalidOperationException>(booking);
    }

    [Fact]
    public async Task BookAppointmentAsync_RefusesATimeWhenThePatientIsBusy_ButNotOneThatWasCancelled()
    {
        var otherDoctor = TestFixtures.CreateUser(role: "Doctor");
        Context.Users.Add(otherDoctor);
        var existing = await AddAppointmentAsync(Tomorrow, doctorId: otherDoctor.Id);
        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.BookAppointmentAsync(_userId, new(_doctorId, Tomorrow)));

        Context.ChangeTracker.Clear();
        await _service.CancelAppointmentAsync(_userId, existing.Id, null);
        Assert.NotNull(await _service.BookAppointmentAsync(_userId, new(_doctorId, Tomorrow)));
    }

    [Fact]
    public async Task BookAppointmentAsync_RefusesTooFarAheadUnknownTypesAndLongReasons()
    {
        await Assert.ThrowsAsync<ArgumentException>(() => _service.BookAppointmentAsync(_userId, new(_doctorId, DateTime.UtcNow.AddDays(181))));
        await Assert.ThrowsAsync<ArgumentException>(() => _service.BookAppointmentAsync(_userId, new(_doctorId, Tomorrow, Type: "Free")));
        await Assert.ThrowsAsync<ArgumentException>(() => _service.BookAppointmentAsync(_userId, new(_doctorId, Tomorrow, Reason: new string('x', 501))));
    }

    [Fact]
    public async Task CancelAppointmentAsync_CancelsAndKeepsTheReason()
    {
        var appointment = await AddAppointmentAsync(Tomorrow, status: AppointmentStatus.Confirmed);
        await _service.CancelAppointmentAsync(_userId, appointment.Id, " Feeling better ");

        var saved = await CreateContext().Appointments.SingleAsync(a => a.Id == appointment.Id);
        Assert.Equal(AppointmentStatus.Cancelled, saved.Status);
        Assert.Equal("Cancelled by the patient: Feeling better", saved.CancelledReason);
    }

    [Fact]
    public async Task RescheduleAppointmentAsync_MovesIt_AndItNeedsConfirmingAgain()
    {
        var appointment = await AddAppointmentAsync(Tomorrow, status: AppointmentStatus.Confirmed);
        await _service.RescheduleAppointmentAsync(_userId, appointment.Id, Tomorrow.AddMinutes(10)); // overlaps only itself

        var saved = await CreateContext().Appointments.SingleAsync(a => a.Id == appointment.Id);
        Assert.Equal((Tomorrow.AddMinutes(10), AppointmentStatus.Scheduled), (saved.ScheduledAtUtc, saved.Status));
    }

    [Fact]
    public async Task RescheduleAppointmentAsync_RefusesPastAndTakenTimes()
    {
        var appointment = await AddAppointmentAsync(Tomorrow);
        await AddAppointmentAsync(Tomorrow.AddHours(3), patientId: Guid.NewGuid());

        await Assert.ThrowsAsync<ArgumentException>(() => _service.RescheduleAppointmentAsync(_userId, appointment.Id, DateTime.UtcNow.AddDays(-1)));
        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.RescheduleAppointmentAsync(_userId, appointment.Id, Tomorrow.AddHours(3)));
        Assert.Equal(Tomorrow, (await CreateContext().Appointments.SingleAsync(a => a.Id == appointment.Id)).ScheduledAtUtc);
    }

    [Fact]
    public async Task AnotherPatientsAppointment_LooksLikeItDoesNotExist()
    {
        var theirs = await AddAppointmentAsync(Tomorrow, patientId: Guid.NewGuid());
        await Assert.ThrowsAsync<KeyNotFoundException>(() => _service.CancelAppointmentAsync(_userId, theirs.Id, null));
        await Assert.ThrowsAsync<KeyNotFoundException>(() => _service.RescheduleAppointmentAsync(_userId, theirs.Id, Tomorrow.AddDays(1)));
        await Assert.ThrowsAsync<KeyNotFoundException>(() => _service.CancelAppointmentAsync(_doctorId, theirs.Id, null));
    }

    [Theory]
    [InlineData(AppointmentStatus.Scheduled, 1)] // less than two hours away
    [InlineData(AppointmentStatus.Completed, 24)]
    [InlineData(AppointmentStatus.Cancelled, 24)]
    [InlineData(AppointmentStatus.InProgress, 24)]
    public async Task AppointmentThatCanNoLongerChange_IsMarkedAndRefused(string status, int hoursAway)
    {
        var appointment = await AddAppointmentAsync(DateTime.UtcNow.AddHours(hoursAway), status: status);

        Assert.False(Assert.Single((await _service.GetAppointmentsAsync(_userId))!).CanChange);
        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CancelAppointmentAsync(_userId, appointment.Id, null));
        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.RescheduleAppointmentAsync(_userId, appointment.Id, Tomorrow.AddDays(1)));
    }

    [Fact]
    public async Task TheHospitalsNotices_CountForPatients_EachForItself()
    {
        var service = TestServices.Portal(Context, rules: new(CancellationNoticeHours: 24, RescheduleNoticeHours: 0));
        var appointment = await AddAppointmentAsync(DateTime.UtcNow.AddHours(3));

        var shown = Assert.Single((await service.GetAppointmentsAsync(_userId))!);
        Assert.Equal((false, true, false), (shown.CanCancel, shown.CanReschedule, shown.CanChange));
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => service.CancelAppointmentAsync(_userId, appointment.Id, null));
        Assert.Contains("Changes close 24 hours before", error.Message);
        await service.RescheduleAppointmentAsync(_userId, appointment.Id, Tomorrow.AddDays(1));
    }

    [Fact]
    public async Task TheHospitalsHorizonAndUsualLength_CountForPatients_AndNotTheHorizonForStaff()
    {
        var rules = new AppointmentPolicy(DurationMinutes: 45, BookingHorizonDays: 10);
        var service = TestServices.Portal(Context, rules: rules);
        var far = Tomorrow.AddDays(20);

        var error = await Assert.ThrowsAsync<ArgumentException>(() => service.BookAppointmentAsync(_userId, new(_doctorId, far)));
        Assert.Contains("within the next 10 days", error.Message);
        Assert.Contains("10 days", (await service.GetAvailableTimesAsync(_userId, _doctorId, DateOnly.FromDateTime(far), null, null))!.Note);

        var id = await TestServices.Portal(CreateContext(), rules: rules).BookAppointmentAsync(_userId, new(_doctorId, Tomorrow.AddDays(2)));
        Assert.Equal(45, (await CreateContext().Appointments.SingleAsync(a => a.Id == id)).DurationMinutes);
        var byStaff = await TestServices.Appointments(CreateContext(), rules: rules).CreateAsync(new(_patientId, _doctorId, far));
        Assert.Equal((far, 45), (byStaff.ScheduledAtUtc, byStaff.DurationMinutes));
    }
}
