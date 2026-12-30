namespace HospitalMS.Business.Models;

public sealed record ChargeItemResponse(
    Guid Id,
    string Code,
    string Description,
    string? Category,
    decimal UnitPrice,
    bool IsActive,
    DateTime CreatedAtUtc,
    string? TariffSection = null,
    string? TariffCode = null,
    string? TariffName = null);

public sealed record CreateChargeItemRequest(
    string Code,
    string Description,
    string? Category,
    decimal UnitPrice,
    bool IsActive = true,
    string? TariffSection = null,
    string? TariffCode = null);

public sealed record UpdateChargeItemRequest(
    string Description,
    string? Category,
    decimal UnitPrice,
    string? TariffSection = null,
    string? TariffCode = null);

public sealed record InvoiceLineItemResponse(
    Guid Id,
    Guid ChargeItemId,
    string ChargeItemCode,
    string Description,
    int Quantity,
    decimal UnitPrice,
    decimal TotalPrice,
    bool IsAutomatic = false);

public sealed record AddLineItemRequest(
    Guid ChargeItemId,
    int Quantity = 1);

public sealed record PaymentResponse(
    Guid Id,
    Guid InvoiceId,
    decimal Amount,
    string Method,
    string? ReferenceNumber,
    string? Notes,
    string RecordedByName,
    DateTime PaidAtUtc,
    decimal TakenBack = 0,
    string? Currency = null,
    decimal? CurrencyAmount = null,
    decimal? ExchangeRate = null);

/// <summary>A refund, reversal or credit note of an invoice, whether it was approved or not.</summary>
public sealed record InvoiceCorrection(
    Guid Id, string Number, string Kind, string Status, decimal Amount, string Reason, DateTime RequestedAtUtc, Guid? PaymentId)
{
    public const string CreditNote = "CreditNote";
}

/// <param name="TakenBack">What was refunded or reversed of it until today.</param>
/// <summary>What a patient gets for one payment. It says what was still owed right after it, whatever was paid later.</summary>
public sealed record PaymentReceipt(
    string ReceiptNumber, Guid InvoiceId, string InvoiceNumber, string PatientName, string PatientMrn,
    decimal Amount, string Method, string? ReferenceNumber, string ReceivedByName, DateTime PaidAtUtc,
    decimal InvoiceTotal, decimal PaidBefore, decimal BalanceAfter, bool InvoiceVoided,
    HospitalIdentity Issuer, decimal CreditedBefore = 0, decimal TakenBack = 0,
    string? Currency = null, decimal? CurrencyAmount = null, decimal? ExchangeRate = null);

/// <param name="Amount">In <paramref name="Currency"/>.</param>
/// <param name="Currency">What the patient pays in. Null: the hospital's currency.</param>
/// <param name="ExchangeRate">The rate that was shown for it. The payment is refused when another one counts by now.</param>
public sealed record RecordPaymentRequest(
    Guid InvoiceId,
    decimal Amount,
    string Method,
    Guid RecordedByUserId,
    string? ReferenceNumber = null,
    string? Notes = null,
    string? Currency = null,
    decimal? ExchangeRate = null);

/// <param name="Issuer">The hospital as it was when the invoice was issued. Null on a draft and in lists.</param>
public sealed record InvoiceResponse(
    Guid Id,
    string InvoiceNumber,
    Guid PatientId,
    string PatientName,
    string PatientMrn,
    Guid? EncounterId,
    string Status,
    decimal SubtotalAmount,
    decimal DiscountAmount,
    decimal TaxAmount,
    decimal TotalAmount,
    decimal PaidAmount,
    decimal BalanceDue,
    DateTime? DueDate,
    string? Notes,
    string CreatedByName,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc,
    IReadOnlyList<InvoiceLineItemResponse> LineItems,
    IReadOnlyList<PaymentResponse> Payments,
    HospitalIdentity? Issuer = null,
    decimal CreditedAmount = 0,
    IReadOnlyList<InvoiceCorrection>? Corrections = null);

public sealed record CreateInvoiceRequest(
    Guid PatientId,
    Guid CreatedByUserId,
    Guid? EncounterId = null,
    DateTime? DueDate = null,
    string? Notes = null);

public sealed record UpdateInvoiceRequest(
    decimal DiscountAmount,
    decimal TaxAmount,
    DateTime? DueDate,
    string? Notes);
