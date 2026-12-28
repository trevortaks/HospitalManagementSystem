namespace HospitalMS.API.Infrastructure;

public static class QueryDates
{
    /// <summary>A date in a query string is read in the server's own zone; bring it back to UTC.</summary>
    public static DateTime? ToUtc(DateTime? value) => value?.Kind switch
    {
        DateTimeKind.Local => value.Value.ToUniversalTime(),
        DateTimeKind.Unspecified => DateTime.SpecifyKind(value.Value, DateTimeKind.Utc),
        _ => value
    };
}
