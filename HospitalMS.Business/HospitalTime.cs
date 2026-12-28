namespace HospitalMS.Business;

/// <summary>
/// The hospital's own time zone (setting <c>Hospital:TimeZone</c>, UTC when it is empty). Times are stored in
/// UTC; working hours, days and staff pages are in hospital time.
/// </summary>
public sealed class HospitalTime(TimeZoneInfo zone)
{
    public const string Setting = "Hospital:TimeZone";

    public static readonly HospitalTime Utc = new(TimeZoneInfo.Utc);

    /// <summary>Throws for an unknown zone: showing appointments at the wrong time is worse than not starting.</summary>
    public static HospitalTime FromId(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return Utc;
        return TimeZoneInfo.TryFindSystemTimeZoneById(id.Trim(), out var zone)
            ? new HospitalTime(zone)
            : throw new InvalidOperationException($"'{id}' in {Setting} is not a time zone. Use a name such as Africa/Harare.");
    }

    public string ZoneId => zone.Id;
    public DateOnly Today => DateOf(DateTime.UtcNow);

    public DateTime ToLocal(DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), zone);

    public DateTime ToUtc(DateTime local)
    {
        local = DateTime.SpecifyKind(local, DateTimeKind.Unspecified);
        // An hour that the clocks skip in spring does not exist; it means the same moment one hour later.
        return TimeZoneInfo.ConvertTimeToUtc(zone.IsInvalidTime(local) ? local.AddHours(1) : local, zone);
    }

    public DateOnly DateOf(DateTime utc) => DateOnly.FromDateTime(ToLocal(utc));

    /// <summary>When a day starts at the hospital, in UTC.</summary>
    public DateTime StartOf(DateOnly date) => ToUtc(date.ToDateTime(TimeOnly.MinValue));
}
