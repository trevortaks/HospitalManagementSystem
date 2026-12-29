using HospitalMS.Business.Services;

namespace HospitalMS.Tests.UnitTests;

public sealed class AgesTests
{
    private static int AgeOn(DateTime now, DateTime born)
    {
        var age = now.Year - born.Year;
        return now < born.AddYears(age) ? age - 1 : age;
    }

    [Theory]
    [InlineData("2026-02-27")]
    [InlineData("2026-02-28")]
    [InlineData("2026-03-01")]
    [InlineData("2028-02-28")]
    [InlineData("2028-02-29")]
    [InlineData("2026-12-31")]
    [InlineData("2027-01-01")]
    public void BornAfter_DividesWhereTheAgeChanges(string today)
    {
        var now = DateTime.Parse(today).AddHours(10);
        foreach (var years in new[] { 1, 2, 18, 31, 51, 65, 66 })
            for (var born = now.Date.AddYears(-years).AddDays(-370); born <= now.Date.AddYears(-years).AddDays(370); born = born.AddDays(1))
                Assert.True((born > Ages.BornAfter(years, now)) == (AgeOn(now, born) < years), $"Born {born:yyyy-MM-dd}, {years} years, on {today}");
    }
}
