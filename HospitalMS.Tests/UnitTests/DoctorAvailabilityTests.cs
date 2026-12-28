using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using HospitalMS.Common.Constants;
using HospitalMS.Common.Time;
using HospitalMS.Data.Persistence;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace HospitalMS.Tests.UnitTests;

/// <summary>
/// Hours, breaks, date changes and leave. The clock stands still on Friday 1 January 2027, 07:00 UTC, and
/// the doctor works on Mondays from 09:00 to 12:00 and 13:00 to 17:00 with a break from 10:30 to 11:00.
/// </summary>
public sealed class DoctorAvailabilityTests : IntegrationTestBase
{
    private static readonly DateTime Now = new(2027, 1, 1, 7, 0, 0, DateTimeKind.Utc);
    private static readonly DateOnly Monday = new(2027, 1, 4);
    private static readonly SchedulePeriodModel[] MondayHours =
    [
        new(DayOfWeek.Monday, new(9, 0), new(12, 0)),
        new(DayOfWeek.Monday, new(10, 30), new(11, 0), SchedulePeriodKind.Break),
        new(DayOfWeek.Monday, new(13, 0), new(17, 0))
    ];

    private readonly User _doctor = TestFixtures.CreateUser(role: UserRoles.Doctor);
    private readonly Patient _patient = TestFixtures.CreatePatient();
    private HospitalClock _clock = new(TimeZoneInfo.Utc, new FixedTime(Now));

    protected override async Task SeedAsync(HospitalDbContext context)
    {
        context.AddRange(_doctor, _patient);
        await context.SaveChangesAsync();
    }

    private DoctorScheduleService Schedules(TestUser? user = null) => TestServices.Schedules(CreateContext(), user, _clock);

    private Task<DoctorScheduleResponse> SetHoursAsync(params SchedulePeriodModel[] periods) =>
        Schedules().SaveAsync(_doctor.Id, null, new(new(2027, 1, 1), null, 30, true, periods));

    private Task<Guid> ChangeAsync(string kind, DateOnly date, TimeOnly? start = null, TimeOnly? end = null, DateOnly? until = null) =>
        Schedules().AddDateChangeAsync(_doctor.Id, new(date, until, kind, start, end));

    private async Task<string[]> TimesAsync(DateOnly date, int? minutes = null, SchedulingPolicy? policy = null) =>
        (await TestServices.Availability(CreateContext(), _clock).GetDayAsync(new(_doctor.Id, minutes), date, policy ?? SchedulingPolicy.Staff))
            .Times.Select(t => t.Label).ToArray();

    /// <summary>Books in hospital time, as reception does.</summary>
    private Task<AppointmentResponse> BookAsync(DateOnly date, TimeOnly time, int minutes = 30) =>
        TestServices.Appointments(CreateContext(), _clock)
            .CreateAsync(new(_patient.Id, _doctor.Id, _clock.ToUtc(date.ToDateTime(time)), minutes));

    private async Task AssertBookableAsync(bool expected, DateOnly date, TimeOnly time, int minutes = 30)
    {
        if (!expected)
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => BookAsync(date, time, minutes));
            return;
        }
        var booked = await BookAsync(date, time, minutes);
        await using var context = CreateContext();
        context.Remove(await context.Appointments.SingleAsync(a => a.Id == booked.Id));
        await context.SaveChangesAsync();
    }

    private async Task AddLeaveAsync(DateTime start, DateTime end, string status = LeaveRequestStatus.Approved)
    {
        await using var context = CreateContext();
        var employee = await context.EmployeeRecords.SingleOrDefaultAsync();
        if (employee is null) context.Add(employee = new EmployeeRecord { UserId = _doctor.Id, EmployeeNumber = "1", JobTitle = "Doctor" });
        context.Add(new LeaveRequest { EmployeeRecordId = employee.Id, StartDate = start, EndDate = end, Status = status });
        await context.SaveChangesAsync();
    }

    [Theory]
    [InlineData(9, 0, 30, true)] // from the first minute
    [InlineData(8, 59, 30, false)]
    [InlineData(11, 30, 30, true)] // to the last minute
    [InlineData(11, 31, 30, false)]
    [InlineData(10, 0, 30, true)] // up to the break
    [InlineData(10, 0, 31, false)]
    [InlineData(10, 30, 15, false)] // in the break
    [InlineData(11, 0, 30, true)] // right after the break
    [InlineData(12, 0, 60, false)] // between the two periods
    [InlineData(16, 0, 60, true)]
    [InlineData(16, 0, 61, false)]
    public async Task Bookings_HaveToFitTheWorkingHours(int hour, int minute, int minutes, bool expected)
    {
        await SetHoursAsync(MondayHours);
        await AssertBookableAsync(expected, Monday, new(hour, minute), minutes);
    }

    [Fact]
    public async Task ADayWithoutPeriods_IsADayOff()
    {
        await SetHoursAsync(MondayHours);
        await AssertBookableAsync(false, Monday.AddDays(1), new(9, 0));
        Assert.Empty(await TimesAsync(Monday.AddDays(1)));
    }

    [Fact]
    public async Task DoctorsWithoutASchedule_CanBeBookedAtAnyTime_AndSuggestUsualHours()
    {
        await AssertBookableAsync(true, Monday, new(3, 0));
        var times = await TimesAsync(Monday);
        Assert.Equal(("08:00", "16:30", 18), (times[0], times[^1], times.Length));
    }

    [Fact]
    public async Task InactiveAndEndedSchedules_DoNotCount()
    {
        var saved = await SetHoursAsync(MondayHours);
        await Schedules().SaveAsync(_doctor.Id, saved.Id, new(new(2027, 1, 1), new(2027, 1, 10), 30, true, MondayHours));
        await AssertBookableAsync(false, Monday, new(3, 0));
        await AssertBookableAsync(true, Monday.AddDays(7), new(3, 0));

        await Schedules().SaveAsync(_doctor.Id, saved.Id, new(new(2027, 1, 1), null, 30, false, MondayHours));
        await AssertBookableAsync(true, Monday, new(3, 0));
    }

    [Theory]
    [InlineData(LeaveRequestStatus.Approved, false)]
    [InlineData(LeaveRequestStatus.Pending, true)]
    [InlineData(LeaveRequestStatus.Rejected, true)]
    [InlineData(LeaveRequestStatus.Cancelled, true)]
    public async Task OnlyApprovedLeave_BlocksBookings_FirstAndLastDayIncluded(string status, bool expected)
    {
        await AddLeaveAsync(Monday.ToDateTime(default), Monday.AddDays(2).ToDateTime(default), status);
        await AssertBookableAsync(expected, Monday, new(0, 0));
        await AssertBookableAsync(expected, Monday.AddDays(2), new(23, 0));
        await AssertBookableAsync(true, Monday.AddDays(3), new(0, 0));
        await AssertBookableAsync(true, Monday.AddDays(-1), new(23, 30));
        await AssertBookableAsync(expected, Monday.AddDays(-1), new(23, 45)); // runs into the leave
    }

    [Fact]
    public async Task LeaveFromTheHrForm_CoversTheSameDates_InAHospitalWestOfUtc()
    {
        _clock = new(TimeZoneInfo.FindSystemTimeZoneById("America/New_York"), new FixedTime(Now));
        await using var context = CreateContext();
        var hr = new HRService(context, _clock);
        var employee = await hr.CreateEmployeeRecordAsync(new(_doctor.Id, "Doctor", EmploymentType.FullTime, Now, 1));
        // The browser sends a date without a time zone.
        var leave = await hr.CreateLeaveRequestAsync(new(employee.Id, LeaveType.Annual, new DateTime(2027, 1, 4), new DateTime(2027, 1, 4)));
        await hr.ReviewLeaveRequestAsync(leave.Id, _doctor.Id, new(true));

        await AssertBookableAsync(true, Monday.AddDays(-1), new(22, 0));
        await AssertBookableAsync(false, Monday, new(1, 0));
        await AssertBookableAsync(false, Monday, new(22, 0));
        await AssertBookableAsync(true, Monday.AddDays(1), new(1, 0));
    }

    [Fact]
    public async Task TimeOff_BlocksTheDayOrAPartOfIt()
    {
        await SetHoursAsync(MondayHours);
        await ChangeAsync(DateChangeKind.Unavailable, Monday, new(14, 0), new(15, 0));
        Assert.Equal(["09:00", "09:30", "10:00", "11:00", "11:30", "13:00", "13:30", "15:00", "15:30", "16:00", "16:30"], await TimesAsync(Monday));

        var change = await ChangeAsync(DateChangeKind.Unavailable, Monday);
        await AssertBookableAsync(false, Monday, new(9, 0));
        await Schedules().RemoveDateChangeAsync(_doctor.Id, change);
        await AssertBookableAsync(true, Monday, new(9, 0));
    }

    [Fact]
    public async Task OtherHours_ReplaceTheWeeklyOnes_AndTheirBreaks_ButNotLeave()
    {
        await SetHoursAsync(MondayHours);
        await ChangeAsync(DateChangeKind.OtherHours, Monday, new(10, 0), new(11, 30));
        await ChangeAsync(DateChangeKind.OtherHours, Monday.AddDays(1), new(18, 0), new(0, 0)); // to midnight

        Assert.Equal(["10:00", "10:30", "11:00"], await TimesAsync(Monday));
        await AssertBookableAsync(false, Monday, new(9, 0));
        await AssertBookableAsync(true, Monday.AddDays(1), new(23, 30));
        await AssertBookableAsync(false, Monday.AddDays(1), new(23, 45)); // Wednesday is off

        await AddLeaveAsync(Monday.ToDateTime(default), Monday.ToDateTime(default));
        await AssertBookableAsync(false, Monday, new(10, 0));
    }

    [Fact]
    public async Task ANightShift_MayRunPastMidnight()
    {
        await SetHoursAsync(new(DayOfWeek.Monday, new(20, 0), new(0, 0)), new(DayOfWeek.Tuesday, new(0, 0), new(6, 0)));
        await AssertBookableAsync(true, Monday, new(23, 30), 60);
        await AssertBookableAsync(false, Monday.AddDays(1), new(5, 30), 60);
    }

    [Fact]
    public async Task FreeTimes_LeaveOutBookedOnes_ButNotTheOneBeingMoved()
    {
        await SetHoursAsync(MondayHours);
        var booked = await BookAsync(Monday, new(9, 15), 30);
        Assert.Equal(["10:00", "11:00"], (await TimesAsync(Monday)).Take(2));
        Assert.Equal(["11:00", "13:00"], (await TimesAsync(Monday, 60)).Take(2));

        var moving = await TestServices.Availability(CreateContext(), _clock)
            .GetDayAsync(new(_doctor.Id, ExceptAppointmentId: booked.Id), Monday, SchedulingPolicy.Staff);
        Assert.Equal("09:00", moving.Times[0].Label);
    }

    [Fact]
    public async Task FreeTimes_LeaveOutTimesWhenThePatientIsBusyElsewhere()
    {
        var other = TestFixtures.CreateUser(role: UserRoles.Doctor);
        Context.Add(other);
        await Context.SaveChangesAsync();
        await SetHoursAsync(MondayHours);
        await TestServices.Appointments(CreateContext(), _clock)
            .CreateAsync(new(_patient.Id, other.Id, _clock.ToUtc(Monday.ToDateTime(new(9, 0)))));

        var availability = TestServices.Availability(CreateContext(), _clock);
        Assert.Equal("09:00", (await availability.GetDayAsync(new(_doctor.Id), Monday, SchedulingPolicy.Staff)).Times[0].Label);
        Assert.Equal("09:30", (await availability.GetDayAsync(new(_doctor.Id, PatientId: _patient.Id), Monday, SchedulingPolicy.Staff)).Times[0].Label);
    }

    [Fact]
    public async Task FreeTimes_StartFromNow_AndPatientsSee180Days()
    {
        _clock = new(TimeZoneInfo.Utc, new FixedTime(new DateTime(2027, 1, 4, 13, 10, 0, DateTimeKind.Utc)));
        await SetHoursAsync(MondayHours);
        Assert.Equal("13:30", (await TimesAsync(Monday))[0]);
        Assert.Empty(await TimesAsync(Monday.AddDays(-7)));
        Assert.NotEmpty(await TimesAsync(Monday.AddDays(7 * 30)));
        Assert.Empty(await TimesAsync(Monday.AddDays(7 * 30), policy: SchedulingPolicy.Portal));
    }

    [Fact]
    public async Task EveryFreeTime_CanBeBooked_AlsoWhenTheClocksChange()
    {
        // 28 March 2027 is a Sunday; London skips from 01:00 to 02:00.
        _clock = new(TimeZoneInfo.FindSystemTimeZoneById("Europe/London"), new FixedTime(Now));
        await SetHoursAsync(new SchedulePeriodModel(DayOfWeek.Sunday, new(0, 0), new(4, 0)));
        var day = await TestServices.Availability(CreateContext(), _clock).GetDayAsync(new(_doctor.Id), new(2027, 3, 28), SchedulingPolicy.Staff);

        Assert.Equal(["00:00", "00:30", "02:00", "02:30", "03:00", "03:30"], day.Times.Select(t => t.Label));
        foreach (var time in day.Times)
            await TestServices.Appointments(CreateContext(), _clock).CreateAsync(new(_patient.Id, _doctor.Id, time.StartUtc));
    }

    [Fact]
    public async Task Overview_CountsFreeTimesPerDay()
    {
        await SetHoursAsync(MondayHours);
        var days = await TestServices.Availability(CreateContext(), _clock).GetDaysAsync(new(_doctor.Id), Monday, 8, SchedulingPolicy.Portal);
        Assert.Equal([13, 0, 0, 0, 0, 0, 0, 13], days.Select(d => d.FreeTimes));
        await Assert.ThrowsAsync<ArgumentException>(() =>
            TestServices.Availability(CreateContext(), _clock).GetDaysAsync(new(_doctor.Id), Monday, 400, SchedulingPolicy.Portal));
    }

    [Fact]
    public async Task Portal_ShowsTheSameTimes_ButNoReason_AndRefusesOthers()
    {
        var account = TestFixtures.CreateUser(role: UserRoles.Patient);
        account.LinkedPatientId = _patient.Id;
        Context.Add(account);
        await Context.SaveChangesAsync();
        await SetHoursAsync(MondayHours);
        await AddLeaveAsync(Monday.AddDays(7).ToDateTime(default), Monday.AddDays(7).ToDateTime(default));
        var portal = TestServices.Portal(CreateContext(), _clock);

        var times = await portal.GetAvailableTimesAsync(account.Id, _doctor.Id, Monday, 30, null);
        Assert.Equal(await TimesAsync(Monday), times!.Times.Select(t => t.Label));
        Assert.DoesNotContain("leave", (await portal.GetAvailableTimesAsync(account.Id, _doctor.Id, Monday.AddDays(7), 30, null))!.Note);
        var refused = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            portal.BookAppointmentAsync(account.Id, new(_doctor.Id, _clock.ToUtc(Monday.AddDays(7).ToDateTime(new(9, 0))))));
        Assert.DoesNotContain("leave", refused.Message);

        // Someone else's appointment cannot be left out to find out when it is.
        await Assert.ThrowsAsync<KeyNotFoundException>(() => portal.GetAvailableTimesAsync(account.Id, _doctor.Id, Monday, 30, Guid.NewGuid()));
        Assert.Null(await portal.GetAvailableTimesAsync(_doctor.Id, _doctor.Id, Monday, 30, null));
    }

    // ── Schedules ───────────────────────────────────────────────────────────

    public static TheoryData<string, SchedulePeriodModel[]> BadPeriods => new()
    {
        { "nothing", [] },
        { "only a break", [new(DayOfWeek.Monday, new(9, 0), new(10, 0), SchedulePeriodKind.Break)] },
        { "ends before it starts", [new(DayOfWeek.Monday, new(12, 0), new(9, 0))] },
        { "overlapping work", [new(DayOfWeek.Monday, new(9, 0), new(12, 0)), new(DayOfWeek.Monday, new(11, 0), new(13, 0))] },
        { "break outside work", [new(DayOfWeek.Monday, new(9, 0), new(12, 0)), new(DayOfWeek.Monday, new(11, 30), new(12, 30), SchedulePeriodKind.Break)] },
        { "unknown kind", [new(DayOfWeek.Monday, new(9, 0), new(12, 0), "Party")] }
    };

    [Theory]
    [MemberData(nameof(BadPeriods))]
    public async Task Schedules_WithInvalidPeriods_AreRefused(string why, SchedulePeriodModel[] periods)
    {
        Assert.NotEmpty(why);
        await Assert.ThrowsAsync<ArgumentException>(() => SetHoursAsync(periods));
    }

    [Fact]
    public async Task TwoActiveSchedules_CannotCoverTheSameDate()
    {
        await SetHoursAsync(MondayHours);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Schedules().SaveAsync(_doctor.Id, null, new(new(2027, 6, 1), null, 30, true, MondayHours)));
        await Schedules().SaveAsync(_doctor.Id, null, new(new(2027, 6, 1), null, 30, false, MondayHours));
    }

    [Fact]
    public async Task WhoMayChangeWhat()
    {
        var self = new TestUser(_doctor.Id, UserRoles.Doctor);
        var colleague = new TestUser(Guid.NewGuid(), UserRoles.Doctor);
        var receptionist = new TestUser(Guid.NewGuid(), UserRoles.Receptionist);
        var nurse = new TestUser(Guid.NewGuid(), UserRoles.Nurse);
        SaveDoctorScheduleRequest hours = new(new(2027, 1, 1), null, 30, false, MondayHours);
        AddDateChangeRequest timeOff = new(Monday, null, DateChangeKind.Unavailable);

        await Schedules(self).SaveAsync(_doctor.Id, null, hours);
        foreach (var user in new[] { colleague, receptionist, nurse })
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => Schedules(user).SaveAsync(_doctor.Id, null, hours));

        await Schedules(self).AddDateChangeAsync(_doctor.Id, timeOff);
        await Schedules(receptionist).AddDateChangeAsync(_doctor.Id, timeOff);
        foreach (var user in new[] { colleague, nurse })
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => Schedules(user).AddDateChangeAsync(_doctor.Id, timeOff));
    }

    [Fact]
    public async Task AppointmentsThatNoLongerFit_AreListed_AndNeverChanged()
    {
        var fits = await BookAsync(Monday, new(9, 0));
        var early = await BookAsync(Monday, new(7, 0));
        var onLeave = await BookAsync(Monday.AddDays(7), new(9, 0));
        Assert.Empty(await Schedules().GetAffectedAsync());

        await SetHoursAsync(MondayHours);
        await AddLeaveAsync(Monday.AddDays(7).ToDateTime(default), Monday.AddDays(7).ToDateTime(default));

        Assert.Equal([early.Id, onLeave.Id], (await Schedules().GetAffectedAsync(_doctor.Id)).Select(a => a.Id));
        Assert.Equal(2, Assert.Single(await Schedules().GetSummariesAsync()).AffectedAppointments);
        Assert.All(await CreateContext().Appointments.ToListAsync(), a => Assert.Equal(AppointmentStatus.Scheduled, a.Status));

        // Rescheduling takes one off the list.
        await TestServices.Appointments(CreateContext(), _clock)
            .UpdateAsync(early.Id, new(_clock.ToUtc(Monday.ToDateTime(new(9, 30))), 30, "General", null, null));
        Assert.Equal([onLeave.Id], (await Schedules().GetAffectedAsync()).Select(a => a.Id));
        Assert.NotEqual(Guid.Empty, fits.Id);
    }
}
