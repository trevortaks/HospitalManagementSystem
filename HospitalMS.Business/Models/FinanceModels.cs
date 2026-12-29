using HospitalMS.Data.Persistence.Entities;

namespace HospitalMS.Business.Models;

/// <summary>The decisions of the hospital about money. The defaults are the strictest ones, except that nothing new is demanded of a payment.</summary>
/// <param name="ManagerApprovalLimit">Up to this amount an accounts manager may approve refunds and credit notes. Null: only an Admin may.</param>
/// <param name="AllowOwnApproval">Whether someone may approve what they asked for, or review their own shift.</param>
/// <param name="RefundOwnCash">Whether someone may give back cash that they took themselves.</param>
/// <param name="CashNeedsShift">Whether cash is only taken and given back in an open shift.</param>
/// <param name="DebtDays">Where the age groups of debts end, for example 30, 60 and 90 days.</param>
/// <param name="DebtFromDueDate">Debts age from the due date where there is one, and otherwise from the day of issue.</param>
/// <param name="PaymentMethods">What can be chosen for a payment. Earlier payments keep theirs.</param>
public sealed record FinancePolicy(
    decimal? ManagerApprovalLimit, bool AllowOwnApproval, bool RefundOwnCash, bool CashNeedsShift,
    IReadOnlyList<int> DebtDays, bool DebtFromDueDate, IReadOnlyList<string> PaymentMethods)
{
    public static readonly FinancePolicy Default = new(null, false, false, false, [30, 60, 90], false, PaymentMethod.All);
}

/// <param name="Previous">What the page showed, so that nobody's change is overwritten unseen.</param>
public sealed record UpdateFinancePolicyRequest(FinancePolicy Policy, FinancePolicy Previous);

// ── Refunds and reversals ────────────────────────────────────────────────────

/// <param name="Id">Chosen by the form: sending the same one again changes nothing.</param>
public sealed record RequestRefundRequest(Guid Id, Guid PaymentId, string Kind, decimal Amount, string? Reason);

public sealed record DecisionRequest(string? Note = null);

/// <param name="Failed">The money could not be given back, so the payment counts again.</param>
public sealed record CloseRefundRequest(bool Failed, string? Method = null, string? Reference = null, string? Note = null);

public sealed record RefundResponse(
    Guid Id, string Number, string Kind, string Status, decimal Amount, string Reason,
    Guid InvoiceId, string InvoiceNumber, string PatientName, string PatientMrn,
    Guid PaymentId, decimal PaymentAmount, string PaymentMethod, DateTime PaidAtUtc, string PaymentTakenBy,
    DateTime RequestedAtUtc, string RequestedBy, DateTime? DecidedAtUtc, string? DecidedBy, string? DecisionNote,
    DateTime? ClosedAtUtc, string? ClosedBy, string? ReturnMethod, string? ReturnReference, string? CloseNote, Guid? ShiftId,
    HospitalIdentity Issuer, bool CanDecide = false, bool CanWithdraw = false, bool CanClose = false);

// ── Credit notes ─────────────────────────────────────────────────────────────

/// <param name="LineId">The line of the invoice.</param>
public sealed record CreditLineRequest(Guid LineId, decimal Amount);

/// <param name="Id">Chosen by the form: sending the same one again changes nothing.</param>
public sealed record RequestCreditNoteRequest(Guid Id, Guid InvoiceId, string Cause, string? Reason, IReadOnlyList<CreditLineRequest> Lines);

public sealed record CreditNoteLineResponse(Guid LineId, string Code, string Description, decimal Amount);

public sealed record CreditNoteResponse(
    Guid Id, string Number, string Status, string Cause, string Reason, decimal Amount,
    Guid InvoiceId, string InvoiceNumber, string PatientName, string PatientMrn,
    DateTime RequestedAtUtc, string RequestedBy, DateTime? DecidedAtUtc, string? DecidedBy, string? DecisionNote,
    IReadOnlyList<CreditNoteLineResponse> Lines, HospitalIdentity Issuer, bool CanDecide = false, bool CanWithdraw = false);

/// <param name="Charged">The line's part of the invoice total, after discount and tax.</param>
/// <param name="Available">What can still be credited: not credited yet, and not asked for.</param>
public sealed record CreditableLine(Guid LineId, string Code, string Description, int Quantity, decimal Charged, decimal Available);

public sealed record CreditableInvoice(Guid InvoiceId, string InvoiceNumber, string PatientName, IReadOnlyList<CreditableLine> Lines, HospitalIdentity Issuer);

// ── Cashier ──────────────────────────────────────────────────────────────────

public sealed record OpenShiftRequest(decimal OpeningCash);

public sealed record CloseShiftRequest(Guid ShiftId, decimal CountedCash, string? Explanation = null);

public sealed record MethodTotals(string Method, decimal Received, decimal Refunded, decimal Reversed)
{
    public decimal Net => Received - Refunded - Reversed;
}

/// <param name="Kind">"Payment", or the kind of the refund.</param>
/// <param name="Amount">Negative when it left the drawer or never was in it.</param>
public sealed record ShiftEntry(DateTime AtUtc, string Kind, string Method, decimal Amount, Guid InvoiceId, string InvoiceNumber, string PatientName);

public sealed record ShiftSummary(
    Guid Id, string CashierName, string Status, DateTime OpenedAtUtc, DateTime? ClosedAtUtc,
    decimal OpeningCash, decimal ExpectedCash, decimal? CountedCash, decimal? Variance, string? ReviewedBy);

public sealed record ShiftReport(
    ShiftSummary Shift, string? VarianceExplanation, DateTime? ReviewedAtUtc, string? ReviewNote,
    IReadOnlyList<MethodTotals> Methods, IReadOnlyList<ShiftEntry> Entries, bool CanReview);

// ── Reports ──────────────────────────────────────────────────────────────────

/// <summary>Days in the hospital's time zone, both included.</summary>
public sealed record PeriodQuery(DateOnly From, DateOnly To);

public sealed record DayCollections(DateOnly Day, IReadOnlyList<MethodTotals> Methods);

/// <param name="WaitingToGoBack">Part of the refunds: approved, but nobody has confirmed yet that the money went back.</param>
/// <param name="OutsideShifts">Part of the cash received: not taken in a cashier's shift.</param>
public sealed record CollectionsReport(
    DateOnly From, DateOnly To, IReadOnlyList<DayCollections> Days, IReadOnlyList<MethodTotals> Methods,
    decimal WaitingToGoBack, decimal OutsideShifts);

/// <summary>One entry of the ledger of adjustments. The amount is negative when it came off what was paid.</summary>
public sealed record AdjustmentRow(
    Guid RefundId, string Number, string Kind, DateTime AtUtc, Guid InvoiceId, string InvoiceNumber, string PatientName, string Method, decimal Amount,
    string Reason, string ApprovedBy, string Status);

public sealed record CreditRow(
    Guid CreditNoteId, string Number, DateTime AtUtc, Guid InvoiceId, string InvoiceNumber, string PatientName, string Cause, decimal Amount, string Reason, string ApprovedBy);

/// <summary>Agrees with the refunds and reversals of the collections, and with the credits of the revenue, of the same days.</summary>
public sealed record CorrectionsReport(DateOnly From, DateOnly To, IReadOnlyList<AdjustmentRow> Adjustments, IReadOnlyList<CreditRow> Credits);

/// <summary>The shifts that were opened in the period.</summary>
public sealed record ShiftsReport(DateOnly From, DateOnly To, IReadOnlyList<ShiftSummary> Shifts);

/// <param name="Invoiced">After discount and tax.</param>
public sealed record RevenueRow(string Name, decimal Invoiced, decimal Credited)
{
    public decimal Net => Invoiced - Credited;
}

public sealed record RevenueBreakdown(
    DateOnly From, DateOnly To, IReadOnlyList<RevenueRow> ByDepartment, IReadOnlyList<RevenueRow> ByService, int Invoices, int CreditNotes);

/// <param name="Insurer">Approved by an insurer and not paid yet.</param>
/// <param name="Undecided">With an insurer who has not decided.</param>
/// <param name="Ages">The whole balance in the age groups of the report.</param>
public sealed record DebtRow(
    Guid PatientId, string PatientName, string PatientMrn, int Invoices, decimal Balance, decimal Insurer, decimal Undecided, IReadOnlyList<decimal> Ages)
{
    public decimal Patient => Balance - Insurer - Undecided;
}

public sealed record InsurerDebt(string Insurer, int Claims, decimal Approved, decimal Undecided);

/// <param name="AgeGroups">For example "0–30 days".</param>
/// <param name="CreditBalances">What patients have paid beyond what they owe now, for example after a credit note. Not taken off the debts.</param>
/// <param name="OnVoided">Money still recorded on voided invoices.</param>
public sealed record BalancesReport(
    DateOnly Day, bool FromDueDate, IReadOnlyList<string> AgeGroups, IReadOnlyList<DebtRow> Patients, IReadOnlyList<InsurerDebt> Insurers,
    decimal CreditBalances, decimal OnVoided)
{
    public decimal Total => Patients.Sum(p => p.Balance);
}

/// <summary>An invoice whose stored totals are not the sum of its records.</summary>
public sealed record LedgerDifference(Guid InvoiceId, string InvoiceNumber, decimal Paid, decimal PaidByRecords, decimal Credited, decimal CreditedByRecords);
