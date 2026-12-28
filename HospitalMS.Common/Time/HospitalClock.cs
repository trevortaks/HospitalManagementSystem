using Microsoft.Extensions.Configuration;

namespace HospitalMS.Common.Time;

/// <summary>
/// The hospital's own time. Times are stored in UTC; everything a person reads or types on a page is in
/// this zone. An Admin chooses it on the Settings page; until then the <c>Hospital:TimeZone</c> setting counts, or else UTC.
/// </summary>
public sealed class HospitalClock(TimeZoneInfo? zone = null, TimeProvider? time = null)
{
    public const string Setting = "Hospital:TimeZone";

    private readonly TimeProvider _time = time ?? TimeProvider.System;

    public TimeZoneInfo Zone { get; } = zone ?? TimeZoneInfo.Utc;

    /// <summary>What pages show next to a time, for example "Europe/London".</summary>
    public string ZoneName => Zone.Equals(TimeZoneInfo.Utc) ? "UTC" : Zone.Id;

    public DateTime UtcNow => _time.GetUtcNow().UtcDateTime;
    public DateTime Now => ToLocal(UtcNow);
    public DateOnly Today => DateOnly.FromDateTime(Now);

    /// <summary>Reads the setting. An unknown zone gives UTC and is reported, so that a typing error cannot stop the hospital.</summary>
    public static HospitalClock FromConfiguration(IConfiguration configuration, Action<string>? warn = null)
    {
        var id = configuration[Setting]?.Trim();
        if (string.IsNullOrEmpty(id)) return new HospitalClock();
        if (TimeZoneInfo.TryFindSystemTimeZoneById(id, out var found)) return new HospitalClock(found);

        warn?.Invoke($"{Setting} is '{id}', which is not a known time zone. Times are shown in UTC.");
        return new HospitalClock();
    }

    /// <summary>The zones an Admin can choose from: UTC and those named after a place, such as "Africa/Harare".</summary>
    public static IEnumerable<TimeZoneInfo> Zones() =>
        TimeZoneInfo.GetSystemTimeZones().Where(z => z.HasIanaId && (z.Id == "UTC" || z.Id.Contains('/')));

    public DateTime ToLocal(DateTime utc) => DateTime.SpecifyKind(
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Zone), DateTimeKind.Unspecified);

    public DateOnly LocalDate(DateTime utc) => DateOnly.FromDateTime(ToLocal(utc));

    /// <summary>
    /// Converts a time that a person typed. A time that is skipped when the clocks go forward is refused.
    /// Of a time that happens twice when they go back, the first one is meant.
    /// </summary>
    public DateTime ToUtc(DateTime local)
    {
        local = DateTime.SpecifyKind(local, DateTimeKind.Unspecified);
        if (Zone.IsInvalidTime(local))
            throw new ArgumentException($"{local:HH:mm} does not exist on {local:d MMMM yyyy}, because the clocks go forward. Choose another time.");
        return Convert(local);
    }

    /// <summary>The moment that is this many minutes after midnight on the wall clock; 1440 is the end of the day.</summary>
    public DateTime AtMinute(DateOnly date, int minute)
    {
        var local = date.ToDateTime(TimeOnly.MinValue).AddMinutes(minute);
        while (Zone.IsInvalidTime(local)) local = local.AddMinutes(1);
        return Convert(local);
    }

    /// <summary>The first moment of the day, and the first moment of the next.</summary>
    public (DateTime FromUtc, DateTime ToUtc) Day(DateOnly date) => (AtMinute(date, 0), AtMinute(date.AddDays(1), 0));

    private DateTime Convert(DateTime local)
    {
        var offset = Zone.IsAmbiguousTime(local) ? Zone.GetAmbiguousTimeOffsets(local).Max() : Zone.GetUtcOffset(local);
        return DateTime.SpecifyKind(local - offset, DateTimeKind.Utc);
    }
}
