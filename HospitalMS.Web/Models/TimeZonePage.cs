using HospitalMS.Business.Models;
using HospitalMS.Common.Time;

namespace HospitalMS.Web.Models;

public sealed record TimeZoneOption(string Id, string Label);

/// <summary>The time zone on the Settings page, with every zone by continent.</summary>
public sealed record TimeZonePage(TimeZoneSettingResponse Setting, IReadOnlyList<IGrouping<string, TimeZoneOption>> Regions)
{
    public static TimeZonePage From(TimeZoneSettingResponse setting, DateTime utcNow) => new(setting,
        [.. HospitalClock.Zones().OrderBy(z => z.Id, StringComparer.Ordinal)
            .GroupBy(z => z.Id.Contains('/') ? z.Id[..z.Id.IndexOf('/')] : "Standard", z => new TimeZoneOption(z.Id, Label(z, utcNow)))]);

    private static string Label(TimeZoneInfo zone, DateTime utcNow)
    {
        var offset = zone.GetUtcOffset(utcNow);
        var place = zone.Id[(zone.Id.IndexOf('/') + 1)..].Replace('_', ' ').Replace("/", ", ");
        return zone.Id == "UTC" ? "UTC" : $"{place} (UTC{(offset < TimeSpan.Zero ? '\u2212' : '+')}{offset:hh\\:mm})";
    }
}
