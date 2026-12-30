using HospitalMS.Common.Audit;

namespace HospitalMS.Data.Persistence.Entities;

/// <summary>
/// The lists a tariff comes in. A code is only unique within its list: 2006 is a private suite in one and a medicine in another.
/// </summary>
public static class TariffSection
{
    /// <summary>Consultations, procedures, radiology, pathology and anaesthetics (ZRVS), also those of general practitioners.</summary>
    public const string Medical = "Medical";
    /// <summary>Wards, theatre and emergency (TPHAU).</summary>
    public const string Hospital = "Hospital";
    public const string Dental = "Dental";
    /// <summary>Therapists, ambulance, family planning and others.</summary>
    public const string Ancillary = "Ancillary";
    public const string Medicines = "Medicines";
    public static readonly string[] All = [Medical, Hospital, Dental, Ancillary, Medicines];
}

/// <summary>What one funder pays from some day on, for example "PSMAS October 2024". Its codes are the industry's; its amounts are its own.</summary>
public sealed class TariffSchedule
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public uint Version { get; set; }
    public required string Name { get; set; }
    /// <summary>ISO 4217. May differ from the hospital's currency.</summary>
    public required string Currency { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    /// <summary>How much of <see cref="Currency"/> is one unit of the hospital's currency. Not used when they are the same.</summary>
    public decimal? ExchangeRate { get; set; }
    public DateTime? ExchangeRateSetAtUtc { get; set; }
    /// <summary>The schemes of the funder, such as Standard and Executive, in the order of its files.</summary>
    public string[] Plans { get; set; } = [];
    /// <summary>What was read last, for the audit trail: the codes themselves are not listed there.</summary>
    public string? LastImport { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>One line of a schedule. Funders list some codes twice, with different descriptions and amounts.</summary>
public sealed class TariffItem : INoAuditLog
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ScheduleId { get; set; }
    public TariffSchedule Schedule { get; set; } = null!;
    public required string Section { get; set; }
    public required string Code { get; set; }
    public required string Description { get; set; }
    /// <summary>What a description such as "- each additional lesion" continues.</summary>
    public string? Continues { get; set; }
    public string? Category { get; set; }
    /// <summary>For the first plan, and for those not in <see cref="PlanAmounts"/>. Null when the funder names no amount.</summary>
    public decimal? Amount { get; set; }
    /// <summary>What stands in place of an amount, for example "BR" (by report).</summary>
    public string? Note { get; set; }
    /// <summary>Only the plans that pay something else than <see cref="Amount"/>.</summary>
    public Dictionary<string, decimal> PlanAmounts { get; set; } = [];
}
