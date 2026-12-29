using System.Globalization;
using HospitalMS.Business.Email;
using HospitalMS.Business.Models;
using HospitalMS.Business.Sms;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Time;
using HospitalMS.Data.Persistence;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace HospitalMS.Business.Services;

/// <summary>What Admins decide about emails and text messages, and what became of each.</summary>
public interface IMessageAdminService
{
    Task<MessageSettingsResponse> GetSettingsAsync(CancellationToken cancellationToken = default);
    Task SetChoicesAsync(UpdateMessageChoicesRequest request, CancellationToken cancellationToken = default);
    Task SetTemplateAsync(string channel, string kind, UpdateMessageTemplateRequest request, CancellationToken cancellationToken = default);

    Task<PagedResult<OutboxRow>> SearchAsync(ListQuery list, string? channel = null, CancellationToken cancellationToken = default);
    Task RetryAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Takes a failed message, or all of them, off the list of problems. It stays in the history.</summary>
    Task SetAsideAsync(Guid? id, CancellationToken cancellationToken = default);
}

public sealed class MessageAdminService(
    HospitalDbContext dbContext, IEmailSender email, ISmsSender sms, AccountOptions site, HospitalIdentity hospital, HospitalClock clock,
    ICurrentUser currentUser, MessageSignal signal) : IMessageAdminService
{
    private const string Lock = "setting:Messages";

    public async Task<MessageSettingsResponse> GetSettingsAsync(CancellationToken cancellationToken = default)
    {
        var own = await dbContext.MessageTemplates.AsNoTracking().ToListAsync(cancellationToken);
        var sampleTime = clock.Day(clock.Today.AddDays(7)).FromUtc.AddHours(10);
        var templates = MessageChannel.All.SelectMany(channel => MessageTexts.KindsFor(channel).Select(kind =>
        {
            var saved = own.SingleOrDefault(t => t.Kind == kind && t.Channel == channel);
            var text = saved is null ? MessageTexts.BuiltIn(kind, channel) : new MessageText(saved.Subject, saved.Text);
            var values = MessageDeliveryService.Values(hospital, clock, site, MessageTexts.IsAppointment(kind) ? sampleTime : null, MessageTexts.IsAppointment(kind) ? "/portal/appointments" : "/portal");
            return new MessageTemplateResponse(kind, channel, text.Subject, text.Text, saved is null, MessageTexts.Fill(text.Text, values));
        }));
        return new MessageSettingsResponse(await dbContext.GetMessageChoicesAsync(cancellationToken), email.IsConfigured, sms.IsConfigured, [.. templates]);
    }

    public async Task SetChoicesAsync(UpdateMessageChoicesRequest request, CancellationToken cancellationToken = default)
    {
        var next = Tidy(request.Choices);
        if (next.ReminderHours is < MessageChoices.MinReminderHours or > MessageChoices.MaxReminderHours)
            throw new ArgumentException($"Reminders can go out {MessageChoices.MinReminderHours} to {MessageChoices.MaxReminderHours} hours before.");

        await using var transaction = await dbContext.BeginLockedAsync([Lock], cancellationToken);
        var current = await dbContext.GetMessageChoicesAsync(cancellationToken);
        if (ToSettings(current) != ToSettings(Tidy(request.Previous)))
            throw new InvalidOperationException("Someone else changed this in the meantime. Reload the page to see it.");
        if (!email.IsConfigured && next.Email.Except(current.Email).Any()) throw new InvalidOperationException("Email is not set up on this server.");
        if (!sms.IsConfigured && next.Sms.Except(current.Sms).Any()) throw new InvalidOperationException("Text messages are not set up on this server.");

        var (emails, texts, hours) = ToSettings(next);
        await SetAsync(HospitalSetting.MessagesByEmail, emails, cancellationToken);
        await SetAsync(HospitalSetting.MessagesBySms, texts, cancellationToken);
        await SetAsync(HospitalSetting.ReminderHours, hours, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
        if (transaction is not null) await transaction.CommitAsync(cancellationToken);
    }

    private static MessageChoices Tidy(MessageChoices choices)
    {
        IReadOnlyList<string> Known(IReadOnlyList<string>? chosen, string channel) =>
            chosen?.Except(MessageTexts.KindsFor(channel)).Any() == true ? throw new ArgumentException("Choose from the messages on the page.")
            : [.. MessageTexts.KindsFor(channel).Where(k => chosen?.Contains(k) == true)];
        return new MessageChoices(Known(choices.Email, MessageChannel.Email), Known(choices.Sms, MessageChannel.Sms), choices.ReminderHours);
    }

    private static (string Email, string Sms, string Hours) ToSettings(MessageChoices c) =>
        (string.Join(',', c.Email), string.Join(',', c.Sms), c.ReminderHours.ToString(CultureInfo.InvariantCulture));

    private async Task SetAsync(string key, string value, CancellationToken cancellationToken)
    {
        var row = await dbContext.HospitalSettings.FindAsync([key], cancellationToken);
        if ((row?.Value ?? "") == value) return;
        if (row is null) dbContext.Add(row = new HospitalSetting { Key = key });
        (row.Value, row.UpdatedAtUtc, row.UpdatedByUserId) = (value, clock.UtcNow, currentUser.Id);
    }

    public async Task SetTemplateAsync(string channel, string kind, UpdateMessageTemplateRequest request, CancellationToken cancellationToken = default)
    {
        var builtIn = MessageTexts.KindsFor(channel).Contains(kind) ? MessageTexts.BuiltIn(kind, channel) : throw new KeyNotFoundException("There is no such message.");
        var next = string.IsNullOrWhiteSpace(request.Text) ? builtIn : MessageTexts.Check(kind, channel, request.Subject, request.Text);

        await using var transaction = await dbContext.BeginLockedAsync([Lock], cancellationToken);
        var saved = await dbContext.MessageTemplates.FindAsync([kind, channel], cancellationToken);
        var current = saved is null ? builtIn : new MessageText(saved.Subject, saved.Text);
        if ((current.Subject ?? "", current.Text) != ((request.PreviousSubject ?? "").Trim(), (request.PreviousText ?? "").ReplaceLineEndings("\n").Trim()))
            throw new InvalidOperationException("Someone else changed this message in the meantime. Reload the page to see it.");

        if (next == builtIn)
        {
            if (saved is not null) dbContext.MessageTemplates.Remove(saved);
        }
        else
        {
            if (saved is null) dbContext.MessageTemplates.Add(saved = new MessageTemplate { Kind = kind, Channel = channel });
            (saved.Subject, saved.Text, saved.UpdatedAtUtc, saved.UpdatedByUserId) = (next.Subject, next.Text, clock.UtcNow, currentUser.Id);
        }
        await dbContext.SaveChangesAsync(cancellationToken);
        if (transaction is not null) await transaction.CommitAsync(cancellationToken);
    }

    public async Task<PagedResult<OutboxRow>> SearchAsync(ListQuery list, string? channel = null, CancellationToken cancellationToken = default)
    {
        IQueryable<OutboxMessage> query = dbContext.OutboxMessages.AsNoTracking().Include(m => m.Patient).Include(m => m.User);
        foreach (var word in Paging.Words(list.Text))
            query = query.Where(m =>
                (m.Patient != null && (m.Patient.FirstName.ToLower().Contains(word) || m.Patient.LastName.ToLower().Contains(word) || m.Patient.MedicalRecordNumber.ToLower().Contains(word)))
                || (m.User != null && m.User.Username.ToLower().Contains(word)));
        if (!string.IsNullOrEmpty(list.Status)) query = query.Where(m => m.Status == list.Status);
        if (!string.IsNullOrEmpty(channel)) query = query.Where(m => m.Channel == channel);
        var sorted = list.Sort == "kind" ? query.By(m => m.Kind, list.Desc) : query.OrderByDescending(m => m.CreatedAtUtc);
        var now = clock.UtcNow;
        return await sorted.ToPageAsync(list.Page, list.PageSize, m => new OutboxRow(
            m.Id, m.Channel, m.Kind, m.Patient is { } p ? $"{p.FirstName} {p.LastName}" : m.User?.Username ?? "", m.PatientId, m.UserId, m.Status, m.Attempts,
            m.CreatedAtUtc, m.NextAttemptAtUtc, m.ExpiresAtUtc, m.FinishedAtUtc, m.Problem, m.Status == OutboxStatus.Failed && m.ExpiresAtUtc > now), cancellationToken);
    }

    public async Task RetryAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var message = await dbContext.OutboxMessages.FindAsync([id], cancellationToken) ?? throw new KeyNotFoundException("There is no such message.");
        if (message.Status != OutboxStatus.Failed) throw new InvalidOperationException("This message has not failed. Reload the page.");
        if (message.ExpiresAtUtc <= clock.UtcNow) throw new InvalidOperationException("It is too late for this message.");
        (message.Status, message.Attempts, message.NextAttemptAtUtc, message.FinishedAtUtc) = (OutboxStatus.Waiting, 0, clock.UtcNow, null);
        await dbContext.SaveChangesAsync(cancellationToken);
        signal.Set();
    }

    public async Task SetAsideAsync(Guid? id, CancellationToken cancellationToken = default)
    {
        var failed = await dbContext.OutboxMessages.Where(m => m.Status == OutboxStatus.Failed && (id == null || m.Id == id)).ToListAsync(cancellationToken);
        if (id is not null && failed.Count == 0) throw new InvalidOperationException("This message has not failed. Reload the page.");
        foreach (var message in failed) message.Status = OutboxStatus.NotNeeded;
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
