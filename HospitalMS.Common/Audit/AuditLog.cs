namespace HospitalMS.Common.Audit;

public sealed class AuditLog
{
    public string? UserId { get; init; }

    public string? Username { get; init; }

    public string Action { get; init; } = string.Empty;

    /// <summary>The entity type (or other resource) the action applies to.</summary>
    public string Resource { get; init; } = string.Empty;

    /// <summary>The primary key of the affected entity, when it has a single-column key.</summary>
    public string? EntityId { get; init; }

    public DateTimeOffset Timestamp { get; init; } = DateTimeOffset.UtcNow;

    /// <summary>Change details (JSON for entity changes), with sensitive values already redacted.</summary>
    public string? Details { get; init; }

    /// <summary>
    /// Names of the properties an entity change touched. When set, the application log records these
    /// names instead of <see cref="Details"/>, so field values (including patient data) stay out of it.
    /// </summary>
    public IReadOnlyList<string>? ChangedProperties { get; init; }

    public string? IpAddress { get; init; }
}
