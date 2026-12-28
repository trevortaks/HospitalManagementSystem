using HospitalMS.Common.Time;
using Microsoft.Extensions.Configuration;

namespace HospitalMS.Tests.UnitTests;

public sealed class HospitalClockTests
{
    private static readonly TimeZoneInfo London = TimeZoneInfo.FindSystemTimeZoneById("Europe/London");
    private static DateTime Utc(int y, int m, int d, int h = 0, int min = 0) => new(y, m, d, h, min, 0, DateTimeKind.Utc);

    private static HospitalClock Read(string? setting, List<string>? warnings = null) => HospitalClock.FromConfiguration(
        new ConfigurationBuilder().AddInMemoryCollection([new(HospitalClock.Setting, setting)]).Build(), m => warnings?.Add(m));

    [Fact]
    public void Setting_IsOptional_AndAMistakeGivesUtcWithAWarning()
    {
        var warnings = new List<string>();
        Assert.Equal("UTC", Read(null, warnings).ZoneName);
        Assert.Equal("UTC", Read("", warnings).ZoneName);
        Assert.Equal("Asia/Tokyo", Read("Asia/Tokyo", warnings).ZoneName);
        Assert.Empty(warnings);

        Assert.Equal("UTC", Read("Atlantis/Capital", warnings).ZoneName);
        Assert.Contains("Atlantis/Capital", Assert.Single(warnings));
    }

    [Fact]
    public void Today_IsTheDateInTheHospital_NotInUtc()
    {
        var clock = new HospitalClock(TimeZoneInfo.FindSystemTimeZoneById("Asia/Tokyo"), new FixedTime(Utc(2027, 3, 1, 20)));
        Assert.Equal(new DateOnly(2027, 3, 2), clock.Today);
        Assert.Equal((Utc(2027, 3, 1, 15), Utc(2027, 3, 2, 15)), clock.Day(clock.Today));
    }

    [Fact]
    public void LocalAndUtc_ConvertBothWays_InSummerAndWinter()
    {
        var clock = new HospitalClock(London);
        Assert.Equal(Utc(2027, 1, 10, 9), clock.ToUtc(new DateTime(2027, 1, 10, 9, 0, 0)));
        Assert.Equal(Utc(2027, 7, 10, 8), clock.ToUtc(new DateTime(2027, 7, 10, 9, 0, 0)));
        Assert.Equal(new DateTime(2027, 7, 10, 9, 0, 0), clock.ToLocal(Utc(2027, 7, 10, 8)));
    }

    [Fact]
    public void ClocksGoForward_TheSkippedHourIsRefused_AndTheDayHas23Hours()
    {
        var clock = new HospitalClock(London); // 28 March 2027, 01:00 becomes 02:00
        Assert.Throws<ArgumentException>(() => clock.ToUtc(new DateTime(2027, 3, 28, 1, 30, 0)));
        Assert.Equal(Utc(2027, 3, 28, 1), clock.ToUtc(new DateTime(2027, 3, 28, 2, 0, 0)));
        var (from, to) = clock.Day(new DateOnly(2027, 3, 28));
        Assert.Equal(23, (to - from).TotalHours);
    }

    [Fact]
    public void ClocksGoBack_TheFirstOfTheTwoIsMeant_AndTheDayHas25Hours()
    {
        var clock = new HospitalClock(London); // 31 October 2027, 02:00 becomes 01:00
        Assert.Equal(Utc(2027, 10, 31, 0, 30), clock.ToUtc(new DateTime(2027, 10, 31, 1, 30, 0)));
        var (from, to) = clock.Day(new DateOnly(2027, 10, 31));
        Assert.Equal(25, (to - from).TotalHours);
    }

    [Fact]
    public void ADayWithoutMidnight_StartsAtItsFirstMoment()
    {
        // Beirut skips from 00:00 to 01:00 on the last Sunday of March.
        var zone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Beirut");
        var day = Enumerable.Range(20, 12).Select(d => new DateOnly(2026, 3, d))
            .Single(d => zone.IsInvalidTime(d.ToDateTime(TimeOnly.MinValue)));
        var (from, to) = new HospitalClock(zone).Day(day);
        Assert.Equal(23, (to - from).TotalHours);
    }
}
