using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using HospitalMS.Data.Persistence.Entities;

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
        _service = TestServices.Appointments(Context);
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

        var svc = TestServices.Appointments(ctx);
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

        var svc = TestServices.Appointments(ctx);
        var result = await svc.GetAllAsync(patientId: _seededPatientId);

        Assert.All(result, a => Assert.Equal(_seededPatientId, a.PatientId));
    }

    private async Task<Guid> SeedAppointmentAsync(string status = AppointmentStatus.Scheduled, DateTime? at = null)
    {
        using var ctx = CreateContext();
        var appt = TestFixtures.CreateAppointment(patientId: _seededPatientId, doctorUserId: _seededDoctorId);
        appt.Status = status;
        if (at is not null) appt.ScheduledAtUtc = at.Value;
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
        var id = await SeedAppointmentAsync(at: DateTime.UtcNow);

        var result = await TestServices.Appointments(CreateContext())
            .PatchStatusAsync(id, new PatchAppointmentStatusRequest(status));

        Assert.Equal(status, result.Status);
    }

    [Fact]
    public async Task PatchStatusAsync_RejectsUnknownStatus()
    {
        var id = await SeedAppointmentAsync();

        await Assert.ThrowsAsync<ArgumentException>(() =>
            TestServices.Appointments(CreateContext()).PatchStatusAsync(id, new PatchAppointmentStatusRequest("Finished")));
    }

    [Fact]
    public async Task PatchStatusAsync_RejectsCancelled_SoReasonIsCapturedViaCancel()
    {
        var id = await SeedAppointmentAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            TestServices.Appointments(CreateContext()).PatchStatusAsync(id, new PatchAppointmentStatusRequest(AppointmentStatus.Cancelled)));
    }

    [Fact]
    public async Task PatchStatusAsync_CannotChangeCancelledAppointment()
    {
        var id = await SeedAppointmentAsync(AppointmentStatus.Cancelled);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            TestServices.Appointments(CreateContext()).PatchStatusAsync(id, new PatchAppointmentStatusRequest(AppointmentStatus.Completed)));
    }
}
