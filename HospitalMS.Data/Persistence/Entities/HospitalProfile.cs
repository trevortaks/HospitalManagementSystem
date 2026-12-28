namespace HospitalMS.Data.Persistence.Entities;

/// <summary>
/// What the hospital calls itself on documents. Rows are only ever added: the newest one counts now, and an
/// invoice or payment keeps the one it was issued with, so that printing it again gives the same document.
/// Never store secrets here: values appear in the audit trail.
/// </summary>
public sealed class HospitalProfile
{
    /// <summary>What documents said before the first profile was saved.</summary>
    public const string DefaultName = "Hospital Management System";

    /// <summary>Counts up, so the highest is the newest.</summary>
    public long Id { get; set; }
    public required string Name { get; set; }
    public string? TradingName { get; set; }
    public string? PhysicalAddress { get; set; }
    public string? PostalAddress { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? Website { get; set; }
    public string? RegistrationNumber { get; set; }
    public string? TaxNumber { get; set; }
    public string? DocumentFooter { get; set; }

    /// <summary>ISO 4217, for example "USD". Null: amounts are shown without a currency.</summary>
    public string? Currency { get; set; }
    public string DateFormat { get; set; } = "d MMM yyyy";
    public string TimeFormat { get; set; } = "HH:mm";

    /// <summary>The name in the file storage. The file stays when the logo changes, for the documents that show it.</summary>
    public string? LogoFile { get; set; }
    public string? LogoContentType { get; set; }

    public DateTime CreatedAtUtc { get; set; }
    public Guid CreatedByUserId { get; set; }
    public User? CreatedByUser { get; set; }
}
