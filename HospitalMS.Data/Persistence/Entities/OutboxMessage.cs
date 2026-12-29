using HospitalMS.Common.Audit;

namespace HospitalMS.Data.Persistence.Entities;

/// <summary>
/// An email or text message that is to be sent. It is saved together with the change it tells about, so neither exists without
/// the other. The text and the address are put together only when it is sent: links with a secret are never stored, and nothing
/// goes to an address or tells of a time that is no longer right.
/// </summary>
public sealed class OutboxMessage : INoAuditLog
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Channel { get; set; } = string.Empty;
    public string Kind { get; set; } = string.Empty;

    /// <summary>Whom it goes to: an account or a patient.</summary>
    public Guid? UserId { get; set; }
    public User? User { get; set; }
    public Guid? PatientId { get; set; }
    public Patient? Patient { get; set; }

    public Guid? SubjectId { get; set; }
    public DateTime? AboutUtc { get; set; }

    /// <summary>Names the event. Each is sent once per channel.</summary>
    public string EventKey { get; set; } = string.Empty;

    public string Status { get; set; } = OutboxStatus.Waiting;
    public int Attempts { get; set; }
    public DateTime CreatedAtUtc { get; set; }

    /// <summary>When to try next. Whoever tries first moves it, so that nobody else sends the same message meanwhile.</summary>
    public DateTime NextAttemptAtUtc { get; set; }

    /// <summary>From here on it would only confuse.</summary>
    public DateTime ExpiresAtUtc { get; set; }
    public DateTime? FinishedAtUtc { get; set; }

    /// <summary>What went wrong, in our own words: answers of mail servers can contain addresses.</summary>
    public string? Problem { get; set; }
    public uint Version { get; set; }
}

public static class MessageChannel
{
    public const string Email = "Email";
    public const string Sms = "Sms";
    public static readonly IReadOnlyList<string> All = [Email, Sms];
}

public static class OutboxStatus
{
    public const string Waiting = "Waiting";
    public const string Sent = "Sent";
    public const string Failed = "Failed";

    /// <summary>No longer needed, for example because the appointment was cancelled meanwhile.</summary>
    public const string NotNeeded = "NotNeeded";
    public static readonly IReadOnlyList<string> All = [Waiting, Sent, Failed, NotNeeded];
}

/// <summary>Messages about accounts, which are always sent when email is set up. The others are <see cref="NotificationKind"/>s.</summary>
public static class AccountMessageKind
{
    public const string PasswordReset = "PasswordReset";
    public const string EmailVerification = "EmailVerification";
    public const string PasswordChanged = "PasswordChanged";
    public static readonly IReadOnlyList<string> All = [PasswordReset, EmailVerification, PasswordChanged];
}

/// <summary>The hospital's own words for a kind of message. Without a row the built-in ones count.</summary>
public sealed class MessageTemplate
{
    public string Kind { get; set; } = string.Empty;
    public string Channel { get; set; } = string.Empty;
    public string? Subject { get; set; }
    public string Text { get; set; } = string.Empty;
    public DateTime UpdatedAtUtc { get; set; }
    public Guid UpdatedByUserId { get; set; }
    public User? UpdatedByUser { get; set; }
}
