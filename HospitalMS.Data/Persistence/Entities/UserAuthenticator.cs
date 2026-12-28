using HospitalMS.Common.Audit;

namespace HospitalMS.Data.Persistence.Entities;

/// <summary>The authenticator app of an account. It counts from <see cref="EnabledAtUtc"/> on; before that it is being set up.</summary>
public sealed class UserAuthenticator : INoAuditLog
{
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;

    /// <summary>Encrypted with a key that is not in the database.</summary>
    [SensitiveData]
    public string Secret { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? EnabledAtUtc { get; set; }

    /// <summary>The time step of the last accepted code, so that no code works twice.</summary>
    public long LastStep { get; set; }
}
