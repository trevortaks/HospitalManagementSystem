namespace HospitalMS.Business.Models;

public static class CalendarFeed
{
    /// <summary>Carries the token from the web app to the API; a header, so that it stays out of request logs.</summary>
    public const string TokenHeader = "X-Calendar-Feed-Token";
}

public sealed record CalendarFeedStatus(bool Enabled);

/// <summary>A new feed token. It is not stored, so this is the only time it can be shown.</summary>
public sealed record CalendarFeedCreated(string Token);
