namespace HospitalMS.Business.Models;

/// <summary>One page of a long list, narrowed down and sorted by the database.</summary>
/// <param name="Text">Every word must be found, for example in the patient's name or record number.</param>
/// <param name="Sort">A column the list knows; anything else gives the list's own order.</param>
public sealed record ListQuery(
    string? Text = null, string? Status = null, Guid? PatientId = null, Guid? EncounterId = null,
    string? Sort = null, bool Desc = false, int Page = 1, int PageSize = 25);

/// <summary>The status that lists of things in use can be narrowed to.</summary>
public static class ActiveState
{
    public const string Active = "Active";
    public const string Inactive = "Inactive";
    public static readonly IReadOnlyList<string> All = [Active, Inactive];
}

/// <summary>The parts of a patient's record that have a list of their own.</summary>
public static class PatientRecordPart
{
    public const string Appointments = "appointments";
    public const string Encounters = "encounters";
    public const string Prescriptions = "prescriptions";
    public const string LabOrders = "lab-orders";
    public const string Imaging = "imaging";
    public const string Invoices = "invoices";
}

/// <summary>How many records a patient has; null where the reader may not know.</summary>
public sealed record PatientRecordCounts(int? Appointments, int? Encounters, int? Prescriptions, int? LabOrders, int? Imaging, int? Invoices);

/// <summary>Work that waits for the signed-in person: how much, never whose.</summary>
public sealed record AttentionItem(string Kind, int Count);

public static class AttentionKind
{
    public const string ResultsToReview = "ResultsToReview";
    public const string PatientsWaiting = "PatientsWaiting";
    public const string PatientsToTriage = "PatientsToTriage";
    public const string PatientsLeaving = "PatientsLeaving";
    public const string TestsToProcess = "TestsToProcess";
    public const string PrescriptionsToDispense = "PrescriptionsToDispense";
    public const string StockShortages = "StockShortages";
    public const string PatientLinks = "PatientLinks";
    public const string DraftInvoices = "DraftInvoices";
    public const string UnbilledVisits = "UnbilledVisits";
    public const string MoneyToApprove = "MoneyToApprove";
    public const string RefundsToReturn = "RefundsToReturn";
    public const string ShiftsToReview = "ShiftsToReview";
    public const string LeaveRequests = "LeaveRequests";
    public const string BackupProblems = "BackupProblems";
    public const string MessagesFailed = "MessagesFailed";
}
