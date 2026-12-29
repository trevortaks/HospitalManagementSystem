using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using HospitalMS.Common.Constants;
using HospitalMS.Common.Time;
using HospitalMS.Data.Persistence.Entities;

namespace HospitalMS.Web.Models;

/// <summary>A button that moves a visit to its next status.</summary>
public sealed record VisitAction(string Target, string Label, bool NeedsReason, string? Confirm = null);

/// <summary>Words for the changes that <see cref="AppointmentLifecycle"/> allows. The API checks them again.</summary>
public static class VisitActions
{
    private static readonly string[] Steps =
    [
        AppointmentStatus.CheckedIn, AppointmentStatus.InTriage, AppointmentStatus.WaitingForDoctor,
        AppointmentStatus.InProgress, AppointmentStatus.Completed
    ];

    public static IReadOnlyList<VisitAction> For(string status, string? role, DateTime startUtc, HospitalClock clock) =>
        [.. AppointmentLifecycle.Next(status, role).Where(r => AppointmentLifecycle.FitsDay(r.To, startUtc, clock)).Select(r => new VisitAction(r.To, Label(r.From, r.To), r.NeedsReason,
            r.To == AppointmentStatus.Completed ? "Complete this visit? Its encounter will be closed too, which cannot be undone." : null))];

    /// <summary>The next step of a visit that goes as usual; null when there is none for this role.</summary>
    public static VisitAction? NextStep(IReadOnlyList<VisitAction> actions) =>
        Steps.Select(step => actions.FirstOrDefault(a => a.Target == step && !a.NeedsReason)).FirstOrDefault(a => a is not null);

    private static string Label(string from, string to) => (from, to) switch
    {
        (AppointmentStatus.NoShow, AppointmentStatus.Scheduled) => "Patient came after all",
        (_, AppointmentStatus.Scheduled) => "Undo check-in",
        (_, AppointmentStatus.Confirmed) => "Confirm",
        (AppointmentStatus.InTriage, AppointmentStatus.CheckedIn) => "Put triage off",
        (_, AppointmentStatus.CheckedIn) => "Check in",
        (AppointmentStatus.WaitingForDoctor, AppointmentStatus.InTriage) => "Triage again",
        (_, AppointmentStatus.InTriage) => "Start triage",
        (AppointmentStatus.CheckedIn, AppointmentStatus.WaitingForDoctor) => "Send to doctor without triage",
        (_, AppointmentStatus.WaitingForDoctor) => "Send to doctor",
        (_, AppointmentStatus.InProgress) => "Start consultation",
        (_, AppointmentStatus.Completed) => "Complete",
        (_, AppointmentStatus.NoShow) => "Mark as no-show",
        _ => "Cancel appointment"
    };
}

/// <param name="Compact">Everything in the menu, without a button for the next step.</param>
public sealed record VisitActionsModel(Guid Id, Guid PatientId, string Status, string PatientName, DateTime StartUtc, bool Compact = false);

/// <summary>Vitals with the age that their normal ranges depend on.</summary>
public sealed record VitalsView(AppointmentVitalsResponse Vitals, DateTime? DateOfBirth);

/// <summary>The button that opens the vitals dialog for a visit.</summary>
public sealed record VitalsButtonModel(Guid Id, string PatientName, DateTime DateOfBirth, AppointmentVitalsResponse? Vitals, string Class = "btn btn-sm btn-outline-primary");

/// <summary>A table of visits on the boards of reception, triage and doctors.</summary>
public sealed record VisitTable(
    IReadOnlyList<VisitItem> Visits, string Empty, bool ShowDoctor = true, bool ShowVitals = false, bool ShowResults = false, bool ShowPhone = false);
