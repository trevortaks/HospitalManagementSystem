using HospitalMS.Common.Audit;

namespace HospitalMS.Data.Persistence.Entities;

/// <summary>A signed-in browser's session, when the web app keeps sessions in the database. Encrypted by the web app.</summary>
public sealed class WebSession : INoAuditLog
{
    /// <summary>Hash of the session's key.</summary>
    public string Id { get; set; } = string.Empty;
    public byte[] Value { get; set; } = [];
    public DateTime ExpiresAtUtc { get; set; }
    public int IdleSeconds { get; set; }
}
