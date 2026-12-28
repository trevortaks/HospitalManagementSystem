using HospitalMS.Business;
using HospitalMS.Data.Persistence.Entities;

namespace HospitalMS.Tests.UnitTests;

public sealed class HospitalTimeTests
{
    [Fact]
    public void Converts_BothWays()
    {
        var time = HospitalTime.FromId("Africa/Harare");
        var utc = new DateTime(2027, 1, 4, 23, 0, 0, DateTimeKind.Utc);
        Assert.Equal(new DateTime(2027, 1, 5, 1, 0, 0), time.ToLocal(utc));
        Assert.Equal(utc, time.ToUtc(new DateTime(2027, 1, 5, 1, 0, 0)));
        Assert.Equal(new DateOnly(2027, 1, 5), time.DateOf(utc));
        Assert.Equal(new DateTime(2027, 1, 4, 22, 0, 0), time.StartOf(new DateOnly(2027, 1, 5)));
    }

    [Fact]
    public void ToUtc_HandlesTheHourThatDoesNotExist() =>
        Assert.Equal(new DateTime(2027, 3, 28, 1, 30, 0),
            HospitalTime.FromId("Europe/London").ToUtc(new DateTime(2027, 3, 28, 1, 30, 0)));

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    public void FromId_IsUtc_WhenNothingIsSet(string? id) => Assert.Equal("UTC", HospitalTime.FromId(id).ZoneId);

    [Fact]
    public void FromId_RefusesAnUnknownZone() =>
        Assert.Contains("Harrare", Assert.Throws<InvalidOperationException>(() => HospitalTime.FromId("Africa/Harrare")).Message);
}

public sealed class AppointmentTransitionsTests
{
    [Theory]
    [InlineData(AppointmentStatus.Scheduled, AppointmentStatus.InProgress, true)]
    [InlineData(AppointmentStatus.CheckedIn, AppointmentStatus.Confirmed, true)]
    [InlineData(AppointmentStatus.NoShow, AppointmentStatus.Scheduled, true)]
    [InlineData(AppointmentStatus.CheckedIn, AppointmentStatus.NoShow, false)]
    [InlineData(AppointmentStatus.InTriage, AppointmentStatus.CheckedIn, false)]
    [InlineData(AppointmentStatus.InProgress, AppointmentStatus.Scheduled, false)]
    [InlineData(AppointmentStatus.NoShow, AppointmentStatus.Completed, false)]
    [InlineData(AppointmentStatus.Scheduled, "Unknown", false)]
    public void CanMove(string from, string to, bool allowed) => Assert.Equal(allowed, AppointmentTransitions.CanMove(from, to));

    [Fact]
    public void NothingLeavesACompletedOrCancelledVisit()
    {
        foreach (var from in new[] { AppointmentStatus.Completed, AppointmentStatus.Cancelled })
            Assert.DoesNotContain(AppointmentStatus.All, to => AppointmentTransitions.CanMove(from, to));
    }
}
