namespace HospitalMS.Business.Services;

/// <summary>
/// A doctor's own appointments behind a secret link, for calendars that cannot sign in.
/// Whoever holds the link can read the feed until it is replaced or turned off.
/// </summary>
public interface ICalendarFeedService
{
    Task<bool> IsEnabledAsync(Guid doctorUserId, CancellationToken cancellationToken = default);
    /// <summary>Turns the feed on and returns its token; an earlier token stops working.</summary>
    Task<string> CreateTokenAsync(Guid doctorUserId, CancellationToken cancellationToken = default);
    Task DisableAsync(Guid doctorUserId, CancellationToken cancellationToken = default);
    /// <summary>The feed as iCalendar text; null when the token does not belong to an active doctor.</summary>
    Task<string?> GetFeedAsync(string token, CancellationToken cancellationToken = default);
}
