namespace HospitalMS.Business.Models;

/// <summary>One kind of care and the charge item chosen for it, if any.</summary>
public sealed record AutomaticPriceRow(
    string SourceKey, string Name, string? Detail, string? ChargeItemCode, string? ChargeItemDescription, decimal? UnitPrice, bool ChargeItemActive);

/// <param name="Previous">The code the form showed, so that a change by someone else is not overwritten unseen.</param>
/// <param name="ChargeItemCode">Null to charge nothing.</param>
public sealed record AutomaticPriceChange(string SourceKey, string? ChargeItemCode, string? Previous);

/// <summary>Something that was done and still needs a decision by accounts.</summary>
public sealed record OpenChargeResponse(
    Guid Id, string Source, string Description, int Quantity, Guid PatientId, string PatientName, string PatientMrn,
    DateTime CreatedAtUtc, bool CancelledAfterIssue, Guid? InvoiceId, string? InvoiceNumber, string? ChargeItemCode, decimal? UnitPrice);
