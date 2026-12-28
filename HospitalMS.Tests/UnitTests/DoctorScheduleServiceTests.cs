using HospitalMS.Business;
using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using HospitalMS.Common.Constants;
using HospitalMS.Data.Persistence.Entities;

namespace HospitalMS.Tests.UnitTests;

public sealed class DoctorScheduleServiceTests : IntegrationTestBase
{
    private static readonly HospitalTime Harare = HospitalTime.FromId("Africa/Harare"); // two hours ahead of UTC, all year
    private static readonly DateOnly Day = Harare.Today.AddDays(7);

    private readonly User _doctor = TestFixtures.CreateUser(role: UserRoles.Doctor);
    private readonly Patient _patient = TestFixtures.CreatePatient();
    private DoctorScheduleService _service = null!;

    protected override async Task SeedAsync(HospitalMS.Data.Persistence.HospitalDbContext context)
    {
        context.AddRange(_doctor, _patient);
        await context.SaveChangesAsync();
    }

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        _service = new DoctorScheduleService(Context, Harare);
    }

    private static WorkingHours Shift(DateOnly day, string start, string end) =>
        new(day.DayOfWeek, TimeOnly.Parse(start), TimeOnly.Parse(end));

    private Task SetHoursAsync(params WorkingHours[] hours) => _service.SetWorkingHoursAsync(_doctor.Id, new(hours));

    private static DateTime At(string time, int days = 0) => Harare.ToUtc(Day.AddDays(days).ToDateTime(TimeOnly.Parse(time)));

    /// <summary>The free times of the day, as the hospital's clock shows them.</summary>
    private async Task<string> FreeAsync(int minutes = 60, Guid? patientId = null, Guid? moving = null)
    {
        var day = Assert.Single((await _service.GetAvailabilityAsync(_doctor.Id, Day, 1, minutes, patientId, moving))!.Days);
        return string.Join(" ", day.FreeFromUtc.Select(t => Harare.ToLocal(t).ToString("HH:mm")));
    }

    private async Task<Appointment> BookAsync(DateTime at, Guid? patientId = null, Guid? doctorId = null, string status = AppointmentStatus.Scheduled)
    {
        var appointment = TestFixtures.CreateAppointment(patientId: patientId ?? Guid.NewGuid(), doctorUserId: doctorId ?? _doctor.Id, status: status);
        appointment.ScheduledAtUtc = at;
        Context.Add(appointment);
        await Context.SaveChangesAsync();
        return appointment;
    }

    private async Task ApproveLeaveAsync(DateOnly first, DateOnly last, string status = LeaveRequestStatus.Approved)
    {
        var employee = new EmployeeRecord { UserId = _doctor.Id, EmployeeNumber = "EMP-1", JobTitle = "Doctor" };
        Context.Add(employee);
        Context.Add(new LeaveRequest
        {
            EmployeeRecordId = employee.Id, Status = status, LeaveType = LeaveType.Sick,
            StartDate = first.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc), EndDate = last.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc)
        });
        await Context.SaveChangesAsync();
    }

    [Fact]
    public async Task FreeTimes_FillTheShifts_InHospitalTime()
    {
        await SetHoursAsync(Shift(Day, "08:00", "11:00"), Shift(Day, "14:00", "15:30"));
        Assert.Equal("08:00 09:00 10:00 14:00", await FreeAsync());
        Assert.Equal("08:00 08:45 09:30 10:15 14:00 14:45", await FreeAsync(45));
    }

    [Fact]
    public async Task FreeTimes_LeaveOutWhatIsTaken()
    {
        await SetHoursAsync(Shift(Day, "08:00", "14:00"));
        await BookAsync(At("09:30")); // touches both 09:00 and nothing after 10:00
        await BookAsync(At("11:00"), status: AppointmentStatus.Cancelled);
        var own = await BookAsync(At("12:00"), _patient.Id, doctorId: Guid.NewGuid());
        await _service.AddTimeOffAsync(_doctor.Id, _doctor.Id, new(At("13:15"), At("13:30")));

        Assert.Equal("08:00 10:00 11:00 12:00", await FreeAsync());
        Assert.Equal("08:00 10:00 11:00", await FreeAsync(patientId: _patient.Id));
        Assert.Equal("08:00 10:00 11:00 12:00", await FreeAsync(patientId: _patient.Id, moving: own.Id));
    }

    [Fact]
    public async Task ANightShift_GoesOnIntoTheNextDay()
    {
        await SetHoursAsync(Shift(Day.AddDays(-1), "22:00", "02:00"), Shift(Day, "22:00", "00:00"));
        Assert.Equal("00:00 01:00 22:00 23:00", await FreeAsync());
        Assert.Null(await _service.FindProblemAsync(_doctor.Id, At("23:30", -1), At("00:30"), false)); // across midnight
        Assert.NotNull(await _service.FindProblemAsync(_doctor.Id, At("23:30"), At("00:30", 1), false));
    }

    [Fact]
    public async Task ApprovedLeave_CoversWholeHospitalDays()
    {
        await SetHoursAsync([.. Enumerable.Range(0, 7).Select(i => Shift(Day.AddDays(i), "00:00", "00:00"))]);
        await ApproveLeaveAsync(Day, Day.AddDays(1));

        var week = (await _service.GetAvailabilityAsync(_doctor.Id, Day.AddDays(-1), 4, 60))!.Days;
        Assert.Equal([false, true, true, false], week.Select(d => d.Away));
        Assert.Equal([24, 0, 0, 24], week.Select(d => d.FreeFromUtc.Count));
        Assert.Null(await _service.FindProblemAsync(_doctor.Id, At("23:00", -1), At("00:00"), false));
        Assert.Contains("away", await _service.FindProblemAsync(_doctor.Id, At("23:30", 1), At("00:30", 2), emergency: true));

        // Why someone is on leave is between them and HR.
        var leave = Assert.Single((await _service.GetAsync(_doctor.Id))!.TimeOff);
        Assert.Equal((null, "Leave", At("00:00"), At("00:00", 2)), (leave.Id, leave.Reason, leave.StartsAtUtc, leave.EndsAtUtc));
    }

    [Fact]
    public async Task LeaveThatIsNotApproved_ChangesNothing()
    {
        await ApproveLeaveAsync(Day, Day, LeaveRequestStatus.Pending);
        Assert.Null(await _service.FindProblemAsync(_doctor.Id, At("09:00"), At("10:00"), false));
    }

    [Fact]
    public async Task WithoutHours_AnyTimeCanBeBooked_AndNoneAreListed()
    {
        Assert.Null(await _service.FindProblemAsync(_doctor.Id, At("03:00"), At("04:00"), false));
        var availability = await _service.GetAvailabilityAsync(_doctor.Id, Day, 1, 30);
        Assert.False(availability!.HasWorkingHours);
        Assert.Empty(availability.Days[0].FreeFromUtc);
    }

    [Fact]
    public async Task OnlyAnEmergency_CanBeOutsideWorkingHours()
    {
        await SetHoursAsync(Shift(Day, "08:00", "12:00"));
        Assert.Null(await _service.FindProblemAsync(_doctor.Id, At("11:30"), At("12:00"), false));
        Assert.Contains("does not work", await _service.FindProblemAsync(_doctor.Id, At("11:45"), At("12:15"), false));
        Assert.Null(await _service.FindProblemAsync(_doctor.Id, At("11:45"), At("12:15"), emergency: true));
    }

    [Fact]
    public async Task SetWorkingHours_RefusesOverlaps_AlsoAroundTheEndOfTheWeek()
    {
        var saturday = new WorkingHours(DayOfWeek.Saturday, new(22, 0), new(6, 0));
        await Assert.ThrowsAsync<ArgumentException>(() => SetHoursAsync(Shift(Day, "08:00", "12:00"), Shift(Day, "11:00", "15:00")));
        await Assert.ThrowsAsync<ArgumentException>(() => SetHoursAsync(saturday, new WorkingHours(DayOfWeek.Sunday, new(5, 0), new(9, 0))));
        await SetHoursAsync(saturday, new WorkingHours(DayOfWeek.Sunday, new(6, 0), new(9, 0)));

        await SetHoursAsync(Shift(Day, "08:00", "12:00")); // replaces both
        Assert.Single((await _service.GetAsync(_doctor.Id))!.Hours);
    }

    [Fact]
    public async Task Schedule_ListsAppointmentsThatNoLongerFit()
    {
        var patient = _patient.Id;
        var early = await BookAsync(At("07:00"), patient);
        await BookAsync(At("09:00"), patient);
        var away = await BookAsync(At("10:00"), patient);
        await SetHoursAsync(Shift(Day, "08:00", "12:00"));
        await _service.AddTimeOffAsync(_doctor.Id, _doctor.Id, new(At("10:00"), At("11:00"), "Meeting"));

        var conflicts = (await _service.GetAsync(_doctor.Id))!.Conflicts;
        Assert.Equal([(early.Id, "Outside working hours"), (away.Id, "During time off")], conflicts.Select(c => (c.AppointmentId, c.Problem)));
    }

    [Fact]
    public async Task TimeOff_IsChecked_AndBelongsToOneDoctor()
    {
        await Assert.ThrowsAsync<ArgumentException>(() => _service.AddTimeOffAsync(_doctor.Id, _doctor.Id, new(At("10:00"), At("10:00"))));
        await Assert.ThrowsAsync<ArgumentException>(() => _service.AddTimeOffAsync(_doctor.Id, _doctor.Id, new(DateTime.UtcNow.AddDays(-2), DateTime.UtcNow.AddDays(-1))));
        await Assert.ThrowsAsync<KeyNotFoundException>(() => _service.AddTimeOffAsync(_patient.Id, _doctor.Id, new(At("10:00"), At("11:00"))));

        var id = await _service.AddTimeOffAsync(_doctor.Id, _doctor.Id, new(At("10:00"), At("11:00")));
        Assert.False(await _service.RemoveTimeOffAsync(Guid.NewGuid(), id));
        Assert.True(await _service.RemoveTimeOffAsync(_doctor.Id, id));
    }

    [Fact]
    public async Task Bookings_ByStaffAndPatients_KeepToTheSchedule()
    {
        var account = TestFixtures.CreateUser(role: UserRoles.Patient);
        account.LinkedPatientId = _patient.Id;
        Context.Add(account);
        await SetHoursAsync(Shift(Day, "08:00", "12:00"));

        CreateAppointmentRequest Staff(string at, string type = AppointmentType.General) => new(_patient.Id, _doctor.Id, At(at), Type: type);
        var appointments = () => TestFixtures.AppointmentService(CreateContext(), Harare);
        var portal = () => TestFixtures.PortalService(CreateContext(), Harare);

        await Assert.ThrowsAsync<InvalidOperationException>(() => appointments().CreateAsync(Staff("13:00")));
        await Assert.ThrowsAsync<InvalidOperationException>(() => portal().BookAppointmentAsync(account.Id, new(_doctor.Id, At("13:00"))));
        // A patient cannot get around the hours by calling it an emergency; staff can.
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            portal().BookAppointmentAsync(account.Id, new(_doctor.Id, At("13:00"), Type: AppointmentType.Emergency)));
        await appointments().CreateAsync(Staff("13:00", AppointmentType.Emergency));
        await portal().BookAppointmentAsync(account.Id, new(_doctor.Id, At("08:00")));

        var free = (await portal().GetAvailabilityAsync(account.Id, _doctor.Id, Day, 1, 60))!.Days[0].FreeFromUtc;
        Assert.Equal([At("09:00"), At("10:00"), At("11:00")], free);
        Assert.Null(await portal().GetAvailabilityAsync(_doctor.Id, _doctor.Id, Day, 1, 60)); // no patient record
    }
}
