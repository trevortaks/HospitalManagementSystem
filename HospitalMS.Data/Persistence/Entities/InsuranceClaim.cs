namespace HospitalMS.Data.Persistence.Entities;

public sealed class InsuranceClaim
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid InvoiceId { get; set; }
    public Guid PatientInsuranceId { get; set; }
    public string ClaimNumber { get; set; } = string.Empty;
    public string Status { get; set; } = ClaimStatus.Pending;
    public decimal? ApprovedAmount { get; set; }
    public string? RejectionReason { get; set; }
    public DateTime SubmittedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? ResolvedAtUtc { get; set; }

    /// <summary>What the lines were compared with when the claim was filed.</summary>
    public string? TariffName { get; set; }
    public string? Plan { get; set; }
    public ICollection<InsuranceClaimLine> Lines { get; set; } = [];

    public Invoice Invoice { get; set; } = null!;
    public PatientInsurance PatientInsurance { get; set; } = null!;
}

/// <summary>One service as it was claimed. Later changes of tariffs, rates and charge items do not change it.</summary>
public sealed class InsuranceClaimLine
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ClaimId { get; set; }
    public int Position { get; set; }
    public string? TariffCode { get; set; }
    public required string Description { get; set; }
    public int Quantity { get; set; }
    public decimal Charged { get; set; }
    /// <summary>In the currency of the invoice, for the whole quantity. Null when the tariff gives no amount.</summary>
    public decimal? Tariff { get; set; }
    /// <summary>Why there is no amount.</summary>
    public string? Note { get; set; }
}

public static class ClaimStatus
{
    public const string Pending   = "Pending";
    public const string Submitted = "Submitted";
    public const string Approved  = "Approved";
    public const string Rejected  = "Rejected";
    public const string Paid      = "Paid";
    public static readonly string[] All = [Pending, Submitted, Approved, Rejected, Paid];
}
