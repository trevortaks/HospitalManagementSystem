using HospitalMS.Web;

namespace HospitalMS.Tests.UnitTests;

public sealed class VitalRangesTests
{
    private static readonly DateTime Today = new(2026, 6, 15);

    [Theory]
    [InlineData(59, "↓")]
    [InlineData(60, "")]
    [InlineData(100, "")]
    [InlineData(101, "↑")]
    [InlineData(null, "")]
    public void Flag_TreatsLimitsAsNormal(int? heartRate, string expected) =>
        Assert.Equal(expected, VitalRanges.Flag(heartRate, VitalRanges.For(null, Today).HeartRate));

    [Fact]
    public void For_UsesAgeAppropriateRanges()
    {
        var infant = VitalRanges.For(Today.AddMonths(-6), Today);
        var adult = VitalRanges.For(Today.AddYears(-40), Today);

        Assert.Equal("", VitalRanges.Flag(140, infant.HeartRate));
        Assert.Equal("↑", VitalRanges.Flag(140, adult.HeartRate));
        Assert.Equal("↓", VitalRanges.Flag(70, infant.HeartRate));
        Assert.Equal("", VitalRanges.Flag(70, adult.HeartRate));
    }

    [Fact]
    public void For_SwitchesToAdultOnThe18thBirthday()
    {
        var dob = Today.AddYears(-18);

        Assert.Equal(110, VitalRanges.For(dob, Today.AddDays(-1)).Systolic.Low);
        Assert.Equal(90, VitalRanges.For(dob, Today).Systolic.Low);
    }

    [Fact]
    public void For_FallsBackToAdult_WhenBirthDateUnknown() =>
        Assert.Equal(VitalRanges.For(Today.AddYears(-40), Today), VitalRanges.For(null, Today));
}
