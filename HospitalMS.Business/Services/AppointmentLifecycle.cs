using HospitalMS.Common.Auth;
using HospitalMS.Common.Constants;
using HospitalMS.Common.Time;
using HospitalMS.Data.Persistence;
using HospitalMS.Data.Persistence.Entities;

namespace HospitalMS.Business.Services;

/// <param name="NeedsReason">An exception to the usual order, so someone has to say why.</param>
public sealed record StatusRule(string From, string To, string[] Roles, bool NeedsReason = false);

/// <summary>
/// The only place that says how an appointment moves from one status to the next, and who may do it:
/// Scheduled, Confirmed, Checked in, In triage, Waiting for doctor, In progress, Completed; or Cancelled, No show.
/// <para>
/// Completed and Cancelled are final. A later visit is a new appointment, and results that come in after a
/// completed visit are handled in an encounter of their own.
/// </para>
/// </summary>
public static class AppointmentLifecycle
{
    private const string Admin = UserRoles.Admin, Doctor = UserRoles.Doctor, Nurse = UserRoles.Nurse, Receptionist = UserRoles.Receptionist;

    public static readonly IReadOnlyList<StatusRule> Rules =
    [
        // The usual way
        new(AppointmentStatus.Scheduled, AppointmentStatus.Confirmed, [Admin, Receptionist, Doctor]),
        new(AppointmentStatus.Scheduled, AppointmentStatus.CheckedIn, [Admin, Receptionist, Nurse]),
        new(AppointmentStatus.Confirmed, AppointmentStatus.CheckedIn, [Admin, Receptionist, Nurse]),
        new(AppointmentStatus.CheckedIn, AppointmentStatus.InTriage, [Admin, Nurse]),
        new(AppointmentStatus.InTriage, AppointmentStatus.WaitingForDoctor, [Admin, Nurse]),
        new(AppointmentStatus.WaitingForDoctor, AppointmentStatus.InProgress, [Admin, Doctor]),
        new(AppointmentStatus.InProgress, AppointmentStatus.Completed, [Admin, Doctor]),

        // The patient does not come
        new(AppointmentStatus.Scheduled, AppointmentStatus.NoShow, [Admin, Receptionist, Doctor]),
        new(AppointmentStatus.Confirmed, AppointmentStatus.NoShow, [Admin, Receptionist, Doctor]),
        new(AppointmentStatus.Scheduled, AppointmentStatus.Cancelled, [Admin, Receptionist, Doctor], NeedsReason: true),
        new(AppointmentStatus.Confirmed, AppointmentStatus.Cancelled, [Admin, Receptionist, Doctor], NeedsReason: true),

        // The patient leaves before seeing the doctor
        new(AppointmentStatus.CheckedIn, AppointmentStatus.Cancelled, [Admin, Receptionist, Doctor], NeedsReason: true),
        new(AppointmentStatus.InTriage, AppointmentStatus.Cancelled, [Admin, Receptionist, Doctor], NeedsReason: true),
        new(AppointmentStatus.WaitingForDoctor, AppointmentStatus.Cancelled, [Admin, Receptionist, Doctor], NeedsReason: true),

        // Without a reception desk or a triage nurse, the doctor starts the visit, or records it afterwards.
        // Existing hospitals work this way, so it needs no reason.
        new(AppointmentStatus.Scheduled, AppointmentStatus.InProgress, [Admin, Doctor]),
        new(AppointmentStatus.Confirmed, AppointmentStatus.InProgress, [Admin, Doctor]),
        new(AppointmentStatus.CheckedIn, AppointmentStatus.InProgress, [Admin, Doctor]),
        new(AppointmentStatus.Scheduled, AppointmentStatus.Completed, [Admin, Doctor]),
        new(AppointmentStatus.Confirmed, AppointmentStatus.Completed, [Admin, Doctor]),

        // Exceptions and corrections
        new(AppointmentStatus.CheckedIn, AppointmentStatus.WaitingForDoctor, [Admin, Nurse], NeedsReason: true), // no triage
        new(AppointmentStatus.InTriage, AppointmentStatus.InProgress, [Admin, Doctor], NeedsReason: true), // cannot wait
        new(AppointmentStatus.InTriage, AppointmentStatus.CheckedIn, [Admin, Nurse], NeedsReason: true), // triage put off
        new(AppointmentStatus.WaitingForDoctor, AppointmentStatus.InTriage, [Admin, Nurse], NeedsReason: true), // look again
        new(AppointmentStatus.CheckedIn, AppointmentStatus.Scheduled, [Admin, Receptionist], NeedsReason: true), // wrong patient
        new(AppointmentStatus.NoShow, AppointmentStatus.Scheduled, [Admin, Receptionist], NeedsReason: true) // came after all
    ];

    public static StatusRule? Find(string from, string to) => Rules.FirstOrDefault(r => r.From == from && r.To == to);

    /// <summary>What someone with this role can do next, for the buttons on a page.</summary>
    public static IEnumerable<StatusRule> Next(string status, string? role) =>
        Rules.Where(r => r.From == status && r.Roles.Contains(role));

    public static bool Allows(string from, string to, string? role) => Find(from, to)?.Roles.Contains(role) == true;

    /// <summary>What a status is called on a page.</summary>
    public static string Label(string status) => status switch
    {
        AppointmentStatus.CheckedIn => "Checked in",
        AppointmentStatus.InTriage => "In triage",
        AppointmentStatus.WaitingForDoctor => "Waiting for doctor",
        AppointmentStatus.InProgress => "In progress",
        AppointmentStatus.NoShow => "No show",
        _ => status
    };

    /// <summary>How far from its start a visit can begin on another day, for visits around midnight.</summary>
    private static readonly TimeSpan DayWindow = TimeSpan.FromHours(12);

    /// <summary>
    /// Whether the day fits. Nothing happens to a visit before its day, except confirming and cancelling. A doctor
    /// may record a past visit afterwards, but a patient is only checked in on the day itself.
    /// </summary>
    public static bool FitsDay(string to, DateTime scheduledAtUtc, HospitalClock clock)
    {
        if (to is not (AppointmentStatus.CheckedIn or AppointmentStatus.InProgress or AppointmentStatus.Completed or AppointmentStatus.NoShow)
            || clock.LocalDate(scheduledAtUtc) == clock.Today
            || (scheduledAtUtc - clock.UtcNow).Duration() <= DayWindow)
            return true;
        return scheduledAtUtc < clock.UtcNow && to != AppointmentStatus.CheckedIn;
    }

    /// <summary>Changes the status and adds it to the history, after checking the rules. Does not save.</summary>
    internal static void ChangeStatus(
        this HospitalDbContext dbContext, Appointment appointment, string to, ICurrentUser user, string? reason, HospitalClock clock)
    {
        if (!AppointmentStatus.All.Contains(to))
            throw new ArgumentException($"'{to}' is not a valid appointment status.");
        if (appointment.Status == to)
            throw new InvalidOperationException($"This appointment is already {Label(to).ToLowerInvariant()}. Reload the page to see its latest state.");

        var rule = Find(appointment.Status, to)
            ?? throw new InvalidOperationException(
                $"An appointment that is {Label(appointment.Status).ToLowerInvariant()} cannot become {Label(to).ToLowerInvariant()}. Reload the page to see its latest state.");
        if (!rule.Roles.Contains(user.Role))
            throw new UnauthorizedAccessException("Your role cannot make this change.");
        reason = reason?.Trim();
        if (rule.NeedsReason && string.IsNullOrEmpty(reason))
            throw new ArgumentException("Give a reason for this change.");
        // Someone who is here already, such as a patient whose triage is put off, has passed this check.
        if (appointment.ArrivedAtUtc is null && !FitsDay(to, appointment.ScheduledAtUtc, clock))
            throw new InvalidOperationException(
                $"This appointment is on {clock.ToLocal(appointment.ScheduledAtUtc).ToString(clock.LongDateFormat)}. Move it to today first.");

        dbContext.RecordStatus(appointment, to, user, reason, clock.UtcNow);
    }

    /// <summary>For changes that have rules of their own, such as those by patients. Does not save.</summary>
    internal static void RecordStatus(
        this HospitalDbContext dbContext, Appointment appointment, string to, ICurrentUser user, string? reason, DateTime nowUtc)
    {
        if (reason?.Length > AppointmentScheduler.MaxReasonLength)
            throw new ArgumentException($"The reason can be at most {AppointmentScheduler.MaxReasonLength} characters long.");

        var isNew = dbContext.Entry(appointment).State is Microsoft.EntityFrameworkCore.EntityState.Added
            or Microsoft.EntityFrameworkCore.EntityState.Detached;
        dbContext.AppointmentStatusChanges.Add(new AppointmentStatusChange
        {
            AppointmentId = appointment.Id,
            FromStatus = isNew ? null : appointment.Status,
            ToStatus = to,
            ChangedAtUtc = nowUtc,
            ChangedByUserId = user.Id,
            Reason = string.IsNullOrEmpty(reason) ? null : reason
        });
        appointment.Status = to;
        if (!isNew) appointment.UpdatedAtUtc = nowUtc;
    }
}
