namespace HospitalMS.Data.Persistence.Entities;

/// <summary>
/// A signed-up patient asking to see their medical record. The names and dates are only what the person
/// claims; staff check them against an identity document before the account is linked.
/// </summary>
public sealed class PatientLinkRequest
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public DateTime DateOfBirth { get; set; }
    public string PhoneNumber { get; set; } = string.Empty;
    /// <summary>As typed by the patient; empty for someone new to the hospital or who does not know it.</summary>
    public string? MedicalRecordNumber { get; set; }
    public string Status { get; set; } = PatientLinkStatus.Pending;
    public DateTime RequestedAtUtc { get; set; } = DateTime.UtcNow;

    /// <summary>The record staff linked, set on approval.</summary>
    public Guid? PatientId { get; set; }
    public Guid? ReviewedByUserId { get; set; }
    public DateTime? ReviewedAtUtc { get; set; }
    /// <summary>Why the request was declined or the link removed. The patient sees this.</summary>
    public string? ReviewNotes { get; set; }

    /// <summary>
    /// Concurrency token. On PostgreSQL this maps to the system column <c>xmin</c>, so two members of
    /// staff cannot both decide the same request.
    /// </summary>
    public uint Version { get; set; }

    public User User { get; set; } = null!;
    public Patient? Patient { get; set; }
    public User? ReviewedByUser { get; set; }
}

public static class PatientLinkStatus
{
    public const string Pending = "Pending";
    public const string Approved = "Approved";
    public const string Rejected = "Rejected";
    public const string Withdrawn = "Withdrawn";
    public const string Revoked = "Revoked";
}
