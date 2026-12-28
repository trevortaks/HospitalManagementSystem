using HospitalMS.Business.Models;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Constants;
using HospitalMS.Data.Persistence;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace HospitalMS.Business.Services;

/// <summary>The signed-in person's own notifications. There is no way to ask for those of anybody else.</summary>
public interface INotificationService
{
    Task<NotificationsResponse> GetAsync(bool unreadOnly, int page, int pageSize, CancellationToken cancellationToken = default);

    /// <summary>The notification, now read. Someone else's counts as missing.</summary>
    Task<NotificationResponse> MarkReadAsync(Guid id, CancellationToken cancellationToken = default);
    Task MarkAllReadAsync(DateTime upToUtc, CancellationToken cancellationToken = default);

    Task<NotificationPreferences> GetPreferencesAsync(CancellationToken cancellationToken = default);
    Task<NotificationPreferences> SetPreferencesAsync(UpdateNotificationPreferencesRequest request, CancellationToken cancellationToken = default);
}

public sealed class NotificationService(HospitalDbContext dbContext, ICurrentUser currentUser) : INotificationService
{
    private IQueryable<Notification> Mine => dbContext.Notifications.Where(n => n.UserId == currentUser.Id);

    public async Task<NotificationsResponse> GetAsync(bool unreadOnly, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        var query = Mine.AsNoTracking();
        if (unreadOnly) query = query.Where(n => n.ReadAtUtc == null);
        return new NotificationsResponse(
            await query.OrderByDescending(n => n.CreatedAtUtc).ToPageAsync(page, pageSize, ToResponse, cancellationToken),
            await Mine.CountAsync(n => n.ReadAtUtc == null, cancellationToken));
    }

    public async Task<NotificationResponse> MarkReadAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var notification = await Mine.SingleOrDefaultAsync(n => n.Id == id, cancellationToken) ?? throw new KeyNotFoundException("There is no such notification.");
        notification.ReadAtUtc ??= DateTime.UtcNow;
        await dbContext.SaveChangesAsync(cancellationToken);
        return ToResponse(notification);
    }

    public async Task MarkAllReadAsync(DateTime upToUtc, CancellationToken cancellationToken = default)
    {
        upToUtc = AppointmentScheduler.AsUtc(upToUtc);
        foreach (var notification in await Mine.Where(n => n.ReadAtUtc == null && n.CreatedAtUtc <= upToUtc).ToListAsync(cancellationToken))
            notification.ReadAtUtc = DateTime.UtcNow;
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<NotificationPreferences> GetPreferencesAsync(CancellationToken cancellationToken = default)
    {
        var off = await dbContext.NotificationMutes.Where(m => m.UserId == currentUser.Id).Select(m => m.Kind).ToListAsync(cancellationToken);
        var record = await MyRecord().AsNoTracking().SingleOrDefaultAsync(cancellationToken);
        return new NotificationPreferences(
            [.. Notices.KindsFor(currentUser.Role).Select(k => new NotificationChoice(k, !off.Contains(k)))],
            record is null ? null : new ContactChoice(!record.NoEmails, !record.NoSms, record.Email, record.PhoneNumber));
    }

    public async Task<NotificationPreferences> SetPreferencesAsync(UpdateNotificationPreferencesRequest request, CancellationToken cancellationToken = default)
    {
        var kinds = Notices.KindsFor(currentUser.Role);
        var off = (request.Off ?? []).Distinct().ToList();
        if (off.Except(kinds).Any()) throw new ArgumentException("Choose from the notifications on the page.");

        // Two forms sent at once must not both add the same row.
        await using (var transaction = await dbContext.BeginLockedAsync([$"notifications:{currentUser.Id}"], cancellationToken))
        {
            var saved = await dbContext.NotificationMutes.Where(m => m.UserId == currentUser.Id).ToListAsync(cancellationToken);
            dbContext.NotificationMutes.RemoveRange(saved.Where(m => !off.Contains(m.Kind)));
            dbContext.NotificationMutes.AddRange(off.Except(saved.Select(m => m.Kind)).Select(k => new NotificationMute { UserId = currentUser.Id, Kind = k }));
            if (request.Contact is { } contact && await MyRecord().SingleOrDefaultAsync(cancellationToken) is { } record)
                (record.NoEmails, record.NoSms) = (!contact.Emails, !contact.Sms);
            await dbContext.SaveChangesAsync(cancellationToken);
            if (transaction is not null) await transaction.CommitAsync(cancellationToken);
        }
        return await GetPreferencesAsync(cancellationToken);
    }

    private IQueryable<Patient> MyRecord() =>
        dbContext.Patients.Where(p => dbContext.Users.Any(u => u.Id == currentUser.Id && u.Role == UserRoles.Patient && u.LinkedPatientId == p.Id));

    private static NotificationResponse ToResponse(Notification n) => new(n.Id, n.Kind, n.Outcome, n.SubjectId, n.AboutUtc, n.CreatedAtUtc, n.ReadAtUtc);
}
