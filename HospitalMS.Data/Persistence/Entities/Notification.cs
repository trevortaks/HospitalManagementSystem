using HospitalMS.Common.Audit;

namespace HospitalMS.Data.Persistence.Entities;

/// <summary>
/// Something that happened and concerns one person. It holds no text and nothing clinical: only what kind of event it was and
/// which record it is about. The page it leads to decides afresh whether the person may see that record.
/// </summary>
public sealed class Notification : INoAuditLog
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;
    public string Kind { get; set; } = string.Empty;

    /// <summary>One of <see cref="NotificationOutcome"/> where the kind has one. Never free text.</summary>
    public string? Outcome { get; set; }
    public Guid? SubjectId { get; set; }

    /// <summary>The time of the appointment, as it was then.</summary>
    public DateTime? AboutUtc { get; set; }

    /// <summary>Names the event. Nobody is told about the same event twice.</summary>
    public string EventKey { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? ReadAtUtc { get; set; }
}

/// <summary>A kind of notification that a person does not want.</summary>
public sealed class NotificationMute : INoAuditLog
{
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;
    public string Kind { get; set; } = string.Empty;
}

/// <summary>That the reminder for an appointment at this time was dealt with. A new time gets a new reminder.</summary>
public sealed class AppointmentReminder : INoAuditLog
{
    public Guid AppointmentId { get; set; }
    public Appointment Appointment { get; set; } = null!;
    public DateTime StartsAtUtc { get; set; }
}

public static class NotificationKind
{
    public const string AppointmentBooked = "AppointmentBooked";
    public const string AppointmentMoved = "AppointmentMoved";
    public const string AppointmentCancelled = "AppointmentCancelled";
    public const string AppointmentReminder = "AppointmentReminder";
    public const string LinkApproved = "LinkApproved";
    public const string LinkRefused = "LinkRefused";
    public const string LinkRemoved = "LinkRemoved";
    public const string LinkRequested = "LinkRequested";
    public const string StockShortage = "StockShortage";
    public const string LeaveDecided = "LeaveDecided";
    public const string RefundDecided = "RefundDecided";
    public const string CreditNoteDecided = "CreditNoteDecided";
}

public static class NotificationOutcome
{
    public const string Approved = "Approved";
    public const string Declined = "Declined";
}
