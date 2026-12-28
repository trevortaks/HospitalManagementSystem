namespace HospitalMS.Business.Models;

/// <param name="TimeZone">The zone in use now.</param>
/// <param name="Saved">What an Admin chose; null when the server's own setting counts.</param>
/// <param name="ServerDefault">The zone of the server's own setting, UTC without one.</param>
public sealed record TimeZoneSettingResponse(
    string TimeZone, string? Saved, string ServerDefault, DateTime? UpdatedAtUtc, string? UpdatedByName);

/// <param name="TimeZone">Null for the server's own setting.</param>
/// <param name="Previous">What was saved when the page was opened, so that nobody's change is overwritten unseen.</param>
public sealed record UpdateTimeZoneRequest(string? TimeZone, string? Previous);
