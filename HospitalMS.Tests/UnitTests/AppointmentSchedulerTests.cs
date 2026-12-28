using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using HospitalMS.Common.Constants;
using HospitalMS.Data.Persistence;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace HospitalMS.Tests.UnitTests;

/// <summary>The rules for staff bookings. PortalServiceTests covers the same scheduler for patients.</summary>
public sealed class AppointmentSchedulerTests : IntegrationTestBase
{
    private readonly User _doctor = TestFixtures.CreateUser(role: UserRoles.Doctor);
    private readonly User _otherDoctor = TestFixtures.CreateUser(role: UserRoles.Doctor);
    private readonly Patient _patient = TestFixtures.CreatePatient();
    private readonly Patient _otherPatient = TestFixtures.CreatePatient(firstName: "John");
    private static DateTime Tomorrow => DateTime.UtcNow.Date.AddDays(1).AddHours(10);

    protected override async Task SeedAsync(HospitalDbContext context)
    {
        context.AddRange(_doctor, _otherDoctor, _patient, _otherPatient);
        await context.SaveChangesAsync();
    }

    /// <summary>Each request gets its own context, as in the API.</summary>
    private AppointmentService Service() => TestServices.Appointments(CreateContext());

    private Task<AppointmentResponse> BookAsync(DateTime at, int minutes = 30, Patient? patient = null, User? doctor = null) =>
        Service().CreateAsync(new((patient ?? _patient).Id, (doctor ?? _doctor).Id, at, minutes));

    private Task<AppointmentResponse> MoveAsync(AppointmentResponse a, DateTime at, int minutes = 30, Guid? doctorId = null, uint? version = null) =>
        Service().UpdateAsync(a.Id, new(at, minutes, a.Type, a.Reason, a.Notes, doctorId, version));

    private async Task SetStatusAsync(Guid id, string status)
    {
        await using var context = CreateContext();
        (await context.Appointments.SingleAsync(a => a.Id == id)).Status = status;
        await context.SaveChangesAsync();
    }

    [Theory]
    [InlineData(-29, 30, false)] // ends inside the existing one
    [InlineData(0, 30, false)]
    [InlineData(29, 30, false)]
    [InlineData(-10, 60, false)] // surrounds it
    [InlineData(10, 5, false)] // within it
    [InlineData(-30, 30, true)] // ends as it starts
    [InlineData(30, 30, true)]
    public async Task Create_RefusesOverlap_ForDoctorAndForPatient(int minutesAfter, int minutes, bool free)
    {
        await BookAsync(Tomorrow);
        var at = Tomorrow.AddMinutes(minutesAfter);

        var sameDoctor = () => BookAsync(at, minutes, _otherPatient);
        if (free) await sameDoctor();
        else Assert.Contains("doctor", (await Assert.ThrowsAsync<InvalidOperationException>(sameDoctor)).Message);

        var samePatient = () => BookAsync(at, minutes, doctor: _otherDoctor);
        if (free) await samePatient();
        else Assert.Contains("patient", (await Assert.ThrowsAsync<InvalidOperationException>(samePatient)).Message);
    }

    [Theory]
    [InlineData(AppointmentStatus.Cancelled, true)]
    [InlineData(AppointmentStatus.NoShow, true)]
    [InlineData(AppointmentStatus.Confirmed, false)]
    [InlineData(AppointmentStatus.Completed, false)]
    public async Task Create_MayReuseTheTime_OnlyWhenTheOtherVisitDoesNotHappen(string status, bool free)
    {
        await SetStatusAsync((await BookAsync(Tomorrow)).Id, status);
        if (free) await BookAsync(Tomorrow, patient: _otherPatient);
        else await Assert.ThrowsAsync<InvalidOperationException>(() => BookAsync(Tomorrow, patient: _otherPatient));
    }

    [Fact]
    public async Task Create_SeesAnAppointmentThatStartedTheDayBefore()
    {
        var midnight = DateTime.UtcNow.Date.AddDays(2);
        await BookAsync(midnight.AddHours(-1), 120);
        await Assert.ThrowsAsync<InvalidOperationException>(() => BookAsync(midnight.AddMinutes(30), patient: _otherPatient));
        await BookAsync(midnight.AddHours(1), patient: _otherPatient);
    }

    [Theory]
    [InlineData(4)]
    [InlineData(0)]
    [InlineData(-30)]
    [InlineData(481)]
    public async Task InvalidDurations_AreRefused(int minutes)
    {
        await Assert.ThrowsAsync<ArgumentException>(() => BookAsync(Tomorrow, minutes));
        var booked = await BookAsync(Tomorrow);
        await Assert.ThrowsAsync<ArgumentException>(() => MoveAsync(booked, Tomorrow, minutes));
    }

    [Theory]
    [InlineData(5)]
    [InlineData(480)]
    public async Task StaffMayBook_FiveMinutesToEightHours(int minutes) =>
        Assert.Equal(minutes, (await BookAsync(Tomorrow, minutes)).DurationMinutes);

    [Fact]
    public async Task PastTimes_AreRefused_AndNoStaffLimitOf180Days()
    {
        await Assert.ThrowsAsync<ArgumentException>(() => BookAsync(DateTime.UtcNow.AddMinutes(-5)));
        var booked = await BookAsync(Tomorrow.AddDays(300));
        await Assert.ThrowsAsync<ArgumentException>(() => MoveAsync(booked, DateTime.UtcNow.AddDays(-1)));
        await Assert.ThrowsAsync<ArgumentException>(() => BookAsync(Tomorrow.AddYears(20)));
    }

    [Fact]
    public async Task OnlyActiveDoctorsAndKnownPatients_CanBeBooked()
    {
        var nurse = TestFixtures.CreateUser(role: UserRoles.Nurse);
        var gone = TestFixtures.CreateUser(role: UserRoles.Doctor);
        gone.IsActive = false;
        Context.AddRange(nurse, gone);
        await Context.SaveChangesAsync();

        await Assert.ThrowsAsync<ArgumentException>(() => BookAsync(Tomorrow, doctor: nurse));
        await Assert.ThrowsAsync<ArgumentException>(() => BookAsync(Tomorrow, doctor: gone));
        await Assert.ThrowsAsync<ArgumentException>(() => BookAsync(Tomorrow, doctor: new User { Id = Guid.NewGuid() }));
        await Assert.ThrowsAsync<ArgumentException>(() => BookAsync(Tomorrow, patient: TestFixtures.CreatePatient()));
        Assert.Empty(CreateContext().Appointments);
    }

    [Fact]
    public async Task Update_MovesAnAppointment_WithoutConflictingWithItself()
    {
        var booked = await BookAsync(Tomorrow);
        Assert.Equal(Tomorrow.AddMinutes(10), (await MoveAsync(booked, Tomorrow.AddMinutes(10))).ScheduledAtUtc);
    }

    [Fact]
    public async Task Update_RefusesATakenTime_AndATakenDoctor()
    {
        await BookAsync(Tomorrow);
        var other = await BookAsync(Tomorrow, patient: _otherPatient, doctor: _otherDoctor);

        await Assert.ThrowsAsync<InvalidOperationException>(() => MoveAsync(other, Tomorrow, doctorId: _doctor.Id));
        Assert.Equal(_doctor.Id, (await MoveAsync(other, Tomorrow.AddHours(1), doctorId: _doctor.Id)).DoctorUserId);
        await Assert.ThrowsAsync<InvalidOperationException>(() => MoveAsync(other, Tomorrow));
    }

    [Theory]
    [InlineData(AppointmentStatus.Completed)]
    [InlineData(AppointmentStatus.Cancelled)]
    [InlineData(AppointmentStatus.NoShow)]
    public async Task Update_RefusesFinishedAppointments(string status)
    {
        var booked = await BookAsync(Tomorrow);
        await SetStatusAsync(booked.Id, status);
        await Assert.ThrowsAsync<InvalidOperationException>(() => MoveAsync(booked, Tomorrow));
    }

    [Fact]
    public async Task Update_DuringTheVisit_AllowsNotesButNoNewTime()
    {
        var booked = await BookAsync(Tomorrow);
        await SetStatusAsync(booked.Id, AppointmentStatus.InProgress);
        Assert.Equal("Bring file", (await MoveAsync(booked with { Notes = "Bring file" }, Tomorrow)).Notes);
        await Assert.ThrowsAsync<InvalidOperationException>(() => MoveAsync(booked, Tomorrow.AddHours(1)));
    }

    [Fact]
    public async Task Update_OfDetailsOnly_WorksOnOldAppointmentsThatBreakTheRules()
    {
        // From before the rules: in the past, and two at the same time.
        var old = TestFixtures.CreateAppointment(patientId: _patient.Id, doctorUserId: _doctor.Id);
        var twin = TestFixtures.CreateAppointment(patientId: _patient.Id, doctorUserId: _doctor.Id);
        old.ScheduledAtUtc = twin.ScheduledAtUtc = DateTime.UtcNow.Date.AddDays(-3);
        Context.AddRange(old, twin);
        await Context.SaveChangesAsync();

        var saved = await Service().UpdateAsync(old.Id, new(old.ScheduledAtUtc, old.DurationMinutes, old.Type, "Corrected", null));
        Assert.Equal("Corrected", saved.Reason);
    }

    [Fact]
    public async Task Update_FromAnOldPage_IsRefused()
    {
        var booked = await BookAsync(Tomorrow);
        await Assert.ThrowsAsync<InvalidOperationException>(() => MoveAsync(booked, Tomorrow.AddHours(1), version: booked.Version + 1));
        await MoveAsync(booked, Tomorrow.AddHours(1), version: booked.Version);
    }

    [Fact]
    public async Task BadDetails_AreRefused()
    {
        await Assert.ThrowsAsync<ArgumentException>(() => Service().CreateAsync(new(_patient.Id, _doctor.Id, Tomorrow, Type: "Party")));
        await Assert.ThrowsAsync<ArgumentException>(() => Service().CreateAsync(new(_patient.Id, _doctor.Id, Tomorrow, Reason: new string('x', 501))));
        await Assert.ThrowsAsync<ArgumentException>(() => Service().CreateAsync(new(_patient.Id, _doctor.Id, Tomorrow, Notes: new string('x', 2001))));
    }
}
