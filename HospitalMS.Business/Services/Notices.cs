using HospitalMS.Business.Models;
using HospitalMS.Common.Constants;
using HospitalMS.Common.Time;
using HospitalMS.Data.Persistence;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace HospitalMS.Business.Services;

/// <summary>
/// Tells people what happened. Everything here only adds rows; the caller saves them together with the change itself, so there is
/// no notification without the change and no change without its notification. Whoever made the change is not notified.
/// </summary>
internal static class Notices
{
    /// <summary>The kinds each role can get, in the order of the preferences page. The hospital's own work counts are not among them.</summary>
    public static IReadOnlyList<string> KindsFor(string? role) => role switch
    {
        UserRoles.Patient =>
        [
            NotificationKind.AppointmentBooked, NotificationKind.AppointmentMoved, NotificationKind.AppointmentCancelled, NotificationKind.AppointmentReminder,
            NotificationKind.LinkApproved, NotificationKind.LinkRefused, NotificationKind.LinkRemoved
        ],
        UserRoles.Doctor => [NotificationKind.AppointmentBooked, NotificationKind.AppointmentMoved, NotificationKind.AppointmentCancelled, NotificationKind.LeaveDecided],
        UserRoles.Receptionist => [NotificationKind.LinkRequested, NotificationKind.LeaveDecided],
        UserRoles.Pharmacist => [NotificationKind.StockShortage, NotificationKind.LeaveDecided],
        UserRoles.Admin or UserRoles.AccountsManager => [NotificationKind.RefundDecided, NotificationKind.CreditNoteDecided, NotificationKind.LeaveDecided],
        null => [],
        _ => [NotificationKind.LeaveDecided]
    };

    public static Task NotifyAsync(
        this HospitalDbContext db, string kind, string eventKey, IReadOnlyCollection<Guid> userIds, Guid? by, DateTime nowUtc, CancellationToken cancellationToken,
        Guid? subjectId = null, DateTime? aboutUtc = null, string? outcome = null) =>
        db.NotifyAsync(db.Users.Where(u => userIds.Contains(u.Id)), kind, eventKey, by, nowUtc, subjectId, aboutUtc, outcome, cancellationToken);

    /// <summary>Everybody who has the role now gets a notification of their own.</summary>
    public static Task NotifyRoleAsync(
        this HospitalDbContext db, string kind, string eventKey, string role, Guid? by, DateTime nowUtc, CancellationToken cancellationToken, Guid? subjectId = null) =>
        db.NotifyAsync(db.Users.Where(u => u.Role == role), kind, eventKey, by, nowUtc, subjectId, null, null, cancellationToken);

    private static async Task NotifyAsync(
        this HospitalDbContext db, IQueryable<User> users, string kind, string eventKey, Guid? by, DateTime nowUtc,
        Guid? subjectId, DateTime? aboutUtc, string? outcome, CancellationToken cancellationToken)
    {
        var recipients = await users
            .Where(u => u.IsActive && u.Id != by
                && !db.NotificationMutes.Any(m => m.UserId == u.Id && m.Kind == kind)
                && !db.Notifications.Any(n => n.UserId == u.Id && n.EventKey == eventKey))
            .Select(u => u.Id).ToListAsync(cancellationToken);
        foreach (var userId in recipients.Where(id => !db.Notifications.Local.Any(n => n.UserId == id && n.EventKey == eventKey)))
            db.Notifications.Add(new Notification
            {
                UserId = userId, Kind = kind, Outcome = outcome, SubjectId = subjectId, AboutUtc = aboutUtc, EventKey = eventKey, CreatedAtUtc = nowUtc
            });
    }

    /// <summary>
    /// Tells the patient and the doctor about an appointment that is still to come. A visit that has begun, or a walk-in, needs no
    /// message: the patient is here.
    /// </summary>
    /// <param name="formerDoctorId">Who had the appointment before, when it went to another doctor.</param>
    public static async Task TellAboutAppointmentAsync(
        this HospitalDbContext db, Appointment appointment, string kind, Guid? by, HospitalClock clock, CancellationToken cancellationToken, Guid? formerDoctorId = null)
    {
        var now = clock.UtcNow;
        if (appointment.IsWalkIn || appointment.ArrivedAtUtc is not null || appointment.ScheduledAtUtc <= now) return;

        // Named after the entry in the appointment's history, or after the time it reminds of.
        var change = kind == NotificationKind.AppointmentReminder ? $"{appointment.Id:N}:{appointment.ScheduledAtUtc:yyyyMMddHHmmss}"
            : $"{db.ChangeTracker.Entries<AppointmentStatusChange>().LastOrDefault(e => e.State == EntityState.Added && e.Entity.AppointmentId == appointment.Id)?.Entity.Id ?? Guid.NewGuid():N}";
        var key = $"{kind}:{change}";

        var accounts = await db.Users.Where(u => u.LinkedPatientId == appointment.PatientId).Select(u => u.Id).ToListAsync(cancellationToken);
        await db.NotifyAsync(kind, key, accounts, by, now, cancellationToken, appointment.Id, appointment.ScheduledAtUtc);
        if (kind != NotificationKind.AppointmentReminder)
        {
            var given = formerDoctorId is { } former && former != appointment.DoctorUserId;
            await db.NotifyAsync(given ? NotificationKind.AppointmentBooked : kind, $"{key}:doctor", [appointment.DoctorUserId], by, now, cancellationToken, appointment.Id, appointment.ScheduledAtUtc);
            if (given) await db.NotifyAsync(NotificationKind.AppointmentCancelled, $"{key}:former", [formerDoctorId!.Value], by, now, cancellationToken, appointment.Id, appointment.ScheduledAtUtc);
        }

        var choices = await db.GetMessageChoicesAsync(cancellationToken);
        if (!MessageChannel.All.Any(c => choices.Sends(c, kind))) return;
        var patient = await db.Patients.Where(p => p.Id == appointment.PatientId).Select(p => new { p.Email, p.PhoneNumber, p.NoEmails, p.NoSms }).SingleAsync(cancellationToken);
        if (choices.Sends(MessageChannel.Email, kind) && !patient.NoEmails && !string.IsNullOrWhiteSpace(patient.Email)) Add(MessageChannel.Email);
        if (choices.Sends(MessageChannel.Sms, kind) && !patient.NoSms && !string.IsNullOrWhiteSpace(patient.PhoneNumber)) Add(MessageChannel.Sms);

        void Add(string channel) => db.OutboxMessages.Add(new OutboxMessage
        {
            Channel = channel, Kind = kind, PatientId = appointment.PatientId, SubjectId = appointment.Id, AboutUtc = appointment.ScheduledAtUtc,
            EventKey = key, CreatedAtUtc = now, NextAttemptAtUtc = now, ExpiresAtUtc = appointment.ScheduledAtUtc
        });
    }

    /// <summary>Tells someone what became of their wish to see a patient record. The reason stays in the application.</summary>
    public static async Task TellAboutLinkAsync(this HospitalDbContext db, PatientLinkRequest link, string kind, DateTime nowUtc, CancellationToken cancellationToken)
    {
        var key = $"{kind}:{link.Id:N}";
        await db.NotifyAsync(kind, key, [link.UserId], link.ReviewedByUserId, nowUtc, cancellationToken, link.Id);
        if ((await db.GetMessageChoicesAsync(cancellationToken)).Sends(MessageChannel.Email, kind))
            db.AddAccountMessage(kind, key, link.UserId, nowUtc, TimeSpan.FromDays(3), link.Id);
    }

    public static void AddAccountMessage(this HospitalDbContext db, string kind, string eventKey, Guid userId, DateTime nowUtc, TimeSpan useful, Guid? subjectId = null) =>
        db.OutboxMessages.Add(new OutboxMessage
        {
            Channel = MessageChannel.Email, Kind = kind, UserId = userId, SubjectId = subjectId,
            EventKey = eventKey, CreatedAtUtc = nowUtc, NextAttemptAtUtc = nowUtc, ExpiresAtUtc = nowUtc + useful
        });

    public static async Task<MessageChoices> GetMessageChoicesAsync(this HospitalDbContext db, CancellationToken cancellationToken)
    {
        string[] keys = [HospitalSetting.MessagesByEmail, HospitalSetting.MessagesBySms, HospitalSetting.ReminderHours];
        var saved = await db.HospitalSettings.AsNoTracking().Where(s => keys.Contains(s.Key)).ToDictionaryAsync(s => s.Key, s => s.Value, cancellationToken);
        return new MessageChoices(
            Kinds(HospitalSetting.MessagesByEmail, MessageChannel.Email), Kinds(HospitalSetting.MessagesBySms, MessageChannel.Sms),
            int.TryParse(saved.GetValueOrDefault(HospitalSetting.ReminderHours), out var hours)
                && hours is >= MessageChoices.MinReminderHours and <= MessageChoices.MaxReminderHours ? hours : MessageChoices.DefaultReminderHours);

        IReadOnlyList<string> Kinds(string key, string channel)
        {
            var chosen = (saved.GetValueOrDefault(key) ?? "").Split(',');
            return [.. MessageTexts.KindsFor(channel).Where(chosen.Contains)];
        }
    }
}
