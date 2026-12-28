using HospitalMS.Business.Models;
using HospitalMS.Data.Persistence.Entities;

namespace HospitalMS.Web.Models;

public sealed class WalkInForm
{
    public Guid? PatientId { get; set; }
    public Guid? DoctorUserId { get; set; }
    public string Type { get; set; } = AppointmentType.General;
    public string? Reason { get; set; }
}

/// <summary>A day of visits with what they were narrowed to.</summary>
public sealed record BoardPage(VisitBoard Board, IReadOnlyList<StaffMember> Doctors, Guid? DoctorUserId, string? Text)
{
    public IReadOnlyList<VisitItem> In(params string[] statuses) => [.. Board.Visits.Where(v => statuses.Contains(v.Status))];
}

public sealed record ReceptionPage(BoardPage Day, PatientPicker WalkInPatient);

public sealed record DoctorQueuePage(
    BoardPage Day, StaffMember? Doctor, ResultWorklist? Results, IReadOnlyList<AppointmentResponse> FollowUps);

public sealed record ResultsPage(ResultWorklist Worklist, ResultFilter Filter, PatientPicker? Patient);

public sealed record ResultFilter(string? Kind = null, string? State = null, bool Mine = false, Guid? PatientId = null);

/// <summary>Whether a result was seen by a doctor, with the button for it.</summary>
public sealed record ResultReview(string Kind, Guid Id, bool HasResult, DateTime? ReviewedAtUtc, string? ReviewedByName);

/// <param name="PatientId">Null in the portal, where a patient reads their own.</param>
public sealed record TimelinePage(
    PatientTimeline Timeline, Guid? PatientId, string? PatientName, string? Type, DateOnly? From, DateOnly? To);
