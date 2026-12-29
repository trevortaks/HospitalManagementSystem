using HospitalMS.Common.Audit;

namespace HospitalMS.Data.Persistence.Entities;

/// <summary>
/// A secret that works once: a link in an email, a step of signing in, or a recovery code. Only its hash is stored.
/// Not in the audit trail row by row; what happens with it is recorded there as an event of the account.
/// </summary>
public sealed class AccountToken : INoAuditLog
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;
    public string Purpose { get; set; } = string.Empty;
    public string TokenHash { get; set; } = string.Empty;

    /// <summary>Where it was sent; null when it was not sent by email.</summary>
    public string? Email { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    /// <summary>Null for recovery codes, which stay valid until they are used or replaced.</summary>
    public DateTime? ExpiresAtUtc { get; set; }
    public DateTime? UsedAtUtc { get; set; }
    public int FailedAttempts { get; set; }
}

public static class AccountTokenPurpose
{
    public const string PasswordReset = "PasswordReset";
    public const string EmailVerification = "EmailVerification";
    public const string SecondFactor = "SecondFactor";
    public const string RecoveryCode = "RecoveryCode";
}
