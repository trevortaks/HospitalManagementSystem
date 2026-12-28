namespace HospitalMS.Business.Services;

/// <summary>Ages as conditions on the date of birth, so that the database can count them.</summary>
internal static class Ages
{
    /// <summary>Whoever was born after this moment is not yet that old. Born on 29 February, one is a year older on the 28th in a common year.</summary>
    public static DateTime BornAfter(int years, DateTime now)
    {
        var limit = now.AddYears(-years);
        if (now is { Month: 2, Day: 28 } && !DateTime.IsLeapYear(now.Year) && DateTime.IsLeapYear(limit.Year)) limit = limit.AddDays(1);
        return DateTime.SpecifyKind(limit, DateTimeKind.Utc);
    }
}
