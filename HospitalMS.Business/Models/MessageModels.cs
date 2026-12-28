namespace HospitalMS.Business.Models;

// ── Notifications of one person ──────────────────────────────────────────────

public sealed record NotificationResponse(
    Guid Id, string Kind, string? Outcome, Guid? SubjectId, DateTime? AboutUtc, DateTime CreatedAtUtc, DateTime? ReadAtUtc);

/// <param name="Unread">All of them, not only those on the page.</param>
public sealed record NotificationsResponse(PagedResult<NotificationResponse> Page, int Unread);

/// <param name="UpToUtc">When the page was loaded, so that one that arrived meanwhile stays unread.</param>
public sealed record MarkNotificationsReadRequest(DateTime UpToUtc);

public sealed record NotificationChoice(string Kind, bool On);

/// <summary>How the hospital may reach a patient about appointments, and where.</summary>
public sealed record ContactChoice(bool Emails, bool Sms, string? Email = null, string? Phone = null);

/// <param name="Contact">For patients who are connected to their record; null for everybody else.</param>
public sealed record NotificationPreferences(IReadOnlyList<NotificationChoice> Choices, ContactChoice? Contact);

public sealed record UpdateNotificationPreferencesRequest(IReadOnlyList<string> Off, ContactChoice? Contact = null);

// ── Emails and text messages, for Admins ─────────────────────────────────────

/// <summary>What the hospital sends. Nothing until an Admin chooses it.</summary>
public sealed record MessageChoices(IReadOnlyList<string> Email, IReadOnlyList<string> Sms, int ReminderHours)
{
    public const int DefaultReminderHours = 24, MinReminderHours = 1, MaxReminderHours = 168;
    public static readonly MessageChoices None = new([], [], DefaultReminderHours);

    public bool Sends(string channel, string kind) => (channel == Data.Persistence.Entities.MessageChannel.Email ? Email : Sms).Contains(kind);
}

/// <param name="Sample">How it reads with invented details.</param>
public sealed record MessageTemplateResponse(string Kind, string Channel, string? Subject, string Text, bool IsBuiltIn, string Sample);

public sealed record MessageSettingsResponse(MessageChoices Choices, bool EmailReady, bool SmsReady, IReadOnlyList<MessageTemplateResponse> Templates);

public sealed record UpdateMessageChoicesRequest(MessageChoices Choices, MessageChoices Previous);

/// <param name="Text">Empty for the built-in words.</param>
public sealed record UpdateMessageTemplateRequest(string? Subject, string? Text, string? PreviousSubject, string? PreviousText);

public sealed record OutboxRow(
    Guid Id, string Channel, string Kind, string Recipient, Guid? PatientId, Guid? UserId, string Status, int Attempts,
    DateTime CreatedAtUtc, DateTime NextAttemptAtUtc, DateTime ExpiresAtUtc, DateTime? FinishedAtUtc, string? Problem, bool CanRetry);
