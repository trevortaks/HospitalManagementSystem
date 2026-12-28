using HospitalMS.Common.Time;
using HospitalMS.Data.Persistence;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace HospitalMS.Business.Services;

public interface IAppointmentReminderService
{
    /// <summary>Adds the reminders that are due, each once, however many servers ask. Returns for how many appointments.</summary>
    Task<int> AddDueAsync(CancellationToken cancellationToken = default);
}

public sealed class AppointmentReminderService(HospitalDbContext dbContext, HospitalClock clock) : IAppointmentReminderService
{
    private const int Batch = 200;

    public async Task<int> AddDueAsync(CancellationToken cancellationToken = default)
    {
        var hours = (await dbContext.GetMessageChoicesAsync(cancellationToken)).ReminderHours;
        var now = clock.UtcNow;
        var until = now.AddHours(hours);

        await using var transaction = await dbContext.BeginLockedAsync(["appointments:reminders"], cancellationToken);
        // Whoever booked or moved it within this time was told just then.
        var due = await dbContext.Appointments
            .Where(a => (a.Status == AppointmentStatus.Scheduled || a.Status == AppointmentStatus.Confirmed) && !a.IsWalkIn
                && a.ScheduledAtUtc > now && a.ScheduledAtUtc <= until
                && !dbContext.AppointmentReminders.Any(r => r.AppointmentId == a.Id && r.StartsAtUtc == a.ScheduledAtUtc)
                && !dbContext.AppointmentStatusChanges.Any(c => c.AppointmentId == a.Id && (c.FromStatus == null || c.FromStatus == c.ToStatus)
                    && c.ChangedAtUtc.AddHours(hours) > a.ScheduledAtUtc))
            .OrderBy(a => a.ScheduledAtUtc).ThenBy(a => a.Id).Take(Batch).AsNoTracking().ToListAsync(cancellationToken);
        foreach (var appointment in due)
        {
            dbContext.AppointmentReminders.Add(new AppointmentReminder { AppointmentId = appointment.Id, StartsAtUtc = appointment.ScheduledAtUtc });
            await dbContext.TellAboutAppointmentAsync(appointment, NotificationKind.AppointmentReminder, null, clock, cancellationToken);
        }
        await dbContext.SaveChangesAsync(cancellationToken);
        if (transaction is not null) await transaction.CommitAsync(cancellationToken);
        return due.Count;
    }
}
