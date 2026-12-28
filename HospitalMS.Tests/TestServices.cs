using HospitalMS.Business.Services;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Constants;
using HospitalMS.Common.Time;
using HospitalMS.Data.Persistence;

namespace HospitalMS.Tests;

public sealed record TestUser(Guid Id, string Role) : ICurrentUser
{
    public static readonly TestUser Admin = new(Guid.Parse("00000000-0000-0000-0000-00000000ad01"), UserRoles.Admin);
}

/// <summary>A clock that stands still at one moment.</summary>
public sealed class FixedTime(DateTime utcNow) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => new(DateTime.SpecifyKind(utcNow, DateTimeKind.Utc));
}

/// <summary>The services with their real parts, as dependency injection puts them together.</summary>
public static class TestServices
{
    public static AvailabilityService Availability(HospitalDbContext context, HospitalClock? clock = null) =>
        new(context, clock ?? new HospitalClock(), new SchedulingOptions());

    public static DoctorScheduleService Schedules(HospitalDbContext context, ICurrentUser? user = null, HospitalClock? clock = null) =>
        new(context, Availability(context, clock), clock ?? new HospitalClock(), user ?? TestUser.Admin);

    public static AppointmentScheduler Scheduler(HospitalDbContext context, HospitalClock? clock = null) =>
        new(context, Availability(context, clock), clock ?? new HospitalClock());

    public static AppointmentService Appointments(HospitalDbContext context, HospitalClock? clock = null) =>
        new(context, Scheduler(context, clock));

    public static PortalService Portal(HospitalDbContext context, HospitalClock? clock = null) =>
        new(context, Scheduler(context, clock), Availability(context, clock));
}
