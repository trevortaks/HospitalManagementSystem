namespace HospitalMS.Business.Models;

/// <summary>One visit on the boards of reception, triage and the doctors.</summary>
/// <param name="StatusSinceUtc">When it got its present status; null for changes from before the history existed.</param>
public sealed record VisitItem(
    Guid Id, Guid PatientId, string PatientName, string PatientMrn, string? PatientPhone, DateTime PatientDateOfBirth,
    Guid DoctorUserId, string DoctorName, DateTime ScheduledAtUtc, int DurationMinutes, string Status, string Type,
    string? Reason, bool IsWalkIn, DateTime? ArrivedAtUtc, int? QueueNumber, DateTime? StatusSinceUtc,
    AppointmentVitalsResponse? Vitals, Guid? OpenEncounterId, int PendingResults, int ResultsToReview);

/// <param name="Counts">How many visits of the day have each status, whatever is searched for.</param>
/// <param name="Arrived">How many of them have checked in, whatever happened since.</param>
public sealed record VisitBoard(
    DateOnly Date, IReadOnlyDictionary<string, int> Counts, int Arrived, int WalkIns, IReadOnlyList<VisitItem> Visits)
{
    public int Count(params string[] statuses) => statuses.Sum(s => Counts.GetValueOrDefault(s));
}

public static class ResultKind
{
    public const string Lab = "Lab";
    public const string Imaging = "Imaging";
    public static readonly string[] All = [Lab, Imaging];
}

public static class ResultState
{
    public const string AwaitingProcessing = "AwaitingProcessing";
    public const string InProgress = "InProgress";
    public const string AwaitingReview = "AwaitingReview";
    public const string Reviewed = "Reviewed";
    public static readonly string[] All = [AwaitingProcessing, InProgress, AwaitingReview, Reviewed];
}

/// <summary>A lab order or imaging request on its way from the order to the doctor who has seen the result.</summary>
public sealed record ResultItem(
    string Kind, Guid Id, Guid PatientId, string PatientName, string PatientMrn, Guid EncounterId, Guid? AppointmentId,
    string Name, string Priority, string Status, string State, string OrderedByName, DateTime OrderedAtUtc,
    DateTime? ResultedAtUtc, bool HasAbnormal, DateTime? ReviewedAtUtc, string? ReviewedByName);

/// <param name="Counts">How many there are in each state with the same other filters.</param>
public sealed record ResultWorklist(PagedResult<ResultItem> Page, IReadOnlyDictionary<string, int> Counts);

/// <summary>A closed encounter without an invoice. Nothing is charged by itself; this only shows what is left to do.</summary>
public sealed record UnbilledVisit(
    Guid EncounterId, Guid PatientId, string PatientName, string PatientMrn, string DoctorName, DateTime ClosedAtUtc);

public static class TimelineEventType
{
    public const string Appointment = "Appointment";
    public const string Arrival = "Arrival";
    public const string Observation = "Observation";
    public const string Encounter = "Encounter";
    public const string Diagnosis = "Diagnosis";
    public const string Lab = "Lab";
    public const string Imaging = "Imaging";
    public const string Prescription = "Prescription";
    public const string Billing = "Billing";
    public static readonly string[] All = [Appointment, Arrival, Observation, Encounter, Diagnosis, Lab, Imaging, Prescription, Billing];
}

/// <param name="LinkId">The record behind the event, for a link to its page.</param>
public sealed record TimelineEvent(
    DateTime AtUtc, string Type, string Title, string? Detail, string? Status, string? By, Guid LinkId);

/// <param name="Types">What this reader may see, for the filter.</param>
/// <param name="NextBeforeUtc">Ask for events before this moment to read on; null at the end.</param>
public sealed record PatientTimeline(IReadOnlyList<TimelineEvent> Events, IReadOnlyList<string> Types, DateTime? NextBeforeUtc);
