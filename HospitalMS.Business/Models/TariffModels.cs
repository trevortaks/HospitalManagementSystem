namespace HospitalMS.Business.Models;

/// <param name="Counts">How many codes there are in each section.</param>
/// <param name="NeedsRate">Its currency is not the hospital's and no exchange rate is known, so nothing can be compared.</param>
/// <param name="Insurers">Who pays by it.</param>
public sealed record TariffScheduleResponse(
    Guid Id, uint Version, string Name, string Currency, DateOnly EffectiveFrom, decimal? ExchangeRate, DateTime? ExchangeRateSetAtUtc,
    IReadOnlyList<string> Plans, string? LastImport, IReadOnlyDictionary<string, int> Counts, bool NeedsRate, IReadOnlyList<string> Insurers);

/// <param name="Version">The version the page showed; 0 for a new schedule.</param>
public sealed record SaveTariffScheduleRequest(string? Name, string? Currency, DateOnly EffectiveFrom, decimal? ExchangeRate, uint Version = 0);

/// <param name="Price">The amount in the hospital's currency; null without an amount or a rate.</param>
public sealed record TariffItemResponse(
    Guid Id, string Section, string Code, string Description, string? Continues, string? Category,
    decimal? Amount, string? Note, IReadOnlyDictionary<string, decimal> PlanAmounts, decimal? Price);

/// <param name="Section">Which list the file is; what the schedule had in it is replaced.</param>
public sealed record ImportTariffRequest(string? Section, string? FileName, byte[]? Content);

/// <param name="WithoutAmount">Codes for which the file has no amount, such as those by report.</param>
/// <param name="Repeated">Codes that are listed more than once.</param>
/// <param name="Remarks">What could not be read.</param>
public sealed record TariffImportResult(int Codes, int WithoutAmount, IReadOnlyList<string> Repeated, IReadOnlyList<string> Remarks);

/// <param name="MarkupPercent">What the hospital charges above the tariff.</param>
public sealed record AddTariffChargesRequest(IReadOnlyList<Guid> ItemIds, decimal MarkupPercent = 0);

/// <param name="Skipped">Why the others were not added.</param>
public sealed record AddTariffChargesResult(int Added, IReadOnlyList<string> Skipped);

/// <param name="Tariff">What the insurer lists for it; null when it names no amount.</param>
/// <param name="Note">Why there is no amount, or what to check.</param>
public sealed record ClaimLineResponse(string? TariffCode, string Description, int Quantity, decimal Charged, decimal? Tariff, string? Note)
{
    /// <summary>An insurer does not pay more than was charged.</summary>
    public decimal? Expected => Tariff is { } t ? Math.Min(t, Charged) : null;
}

/// <summary>An invoice as an insurer sees it. Before it is filed, <paramref name="ClaimId"/> is null and it is worked out from the tariff of the day of treatment.</summary>
/// <param name="TariffName">The schedule it was compared with; null when the insurer had none on the day of treatment.</param>
public sealed record ClaimForm(
    Guid? ClaimId, string? ClaimNumber, string? Status, DateTime? SubmittedAtUtc,
    Guid InvoiceId, string InvoiceNumber, string InvoiceStatus, DateTime InvoiceDateUtc,
    string PatientName, string PatientMrn, DateTime? DateOfBirth, string? DoctorName,
    Guid PatientInsuranceId, string ProviderName, string PolicyNumber, string? GroupNumber, string? TariffName, string? Plan,
    HospitalIdentity? Issuer, IReadOnlyList<ClaimLineResponse> Lines)
{
    public decimal Charged => Lines.Sum(l => l.Charged);
    public decimal Expected => Lines.Sum(l => l.Expected ?? 0);
    /// <summary>Charged above the tariff: for the patient.</summary>
    public decimal Shortfall => Lines.Sum(l => l.Expected is { } e ? l.Charged - e : 0);
    /// <summary>Only the insurer can say what it pays for these.</summary>
    public decimal Unknown => Lines.Where(l => l.Expected is null).Sum(l => l.Charged);
}

public sealed record SetProviderTariffsRequest(IReadOnlyList<Guid>? TariffScheduleIds);

public sealed record SetInsurancePlanRequest(string? Plan);
