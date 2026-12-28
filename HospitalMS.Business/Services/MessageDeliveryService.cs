using System.Net.Mail;
using HospitalMS.Business.Email;
using HospitalMS.Business.Models;
using HospitalMS.Business.Sms;
using HospitalMS.Common.Time;
using HospitalMS.Data.Persistence;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace HospitalMS.Business.Services;

public interface IMessageDeliveryService
{
    /// <summary>Sends what is due, and gives up on what is too late. Returns how many were sent.</summary>
    Task<int> DeliverDueAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Works the outbox off. Before a message leaves, its row says so; if the program stops right then, the message is tried again
/// later. So a message can, rarely, arrive twice, but it is never lost silently.
/// </summary>
public sealed class MessageDeliveryService(
    HospitalDbContext dbContext, IEmailSender email, ISmsSender sms, SmsOptions smsOptions, IAccountRecoveryService accounts,
    AccountOptions site, HospitalIdentity hospital, HospitalClock clock, ILogger<MessageDeliveryService> logger) : IMessageDeliveryService
{
    private const int MaxPerRound = 100;

    /// <summary>How long one attempt can take at most, before another may begin.</summary>
    internal static readonly TimeSpan Claim = TimeSpan.FromMinutes(5);

    /// <summary>The pause after each failed attempt. After the last one the message has failed.</summary>
    internal static readonly TimeSpan[] Pauses =
        [TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(15), TimeSpan.FromHours(1), TimeSpan.FromHours(3), TimeSpan.FromHours(6), TimeSpan.FromHours(12)];

    public async Task<int> DeliverDueAsync(CancellationToken cancellationToken = default)
    {
        await GiveUpLateOnesAsync(cancellationToken);
        var ready = MessageChannel.All.Where(c => c == MessageChannel.Email ? email.IsConfigured : sms.IsConfigured).ToList();
        var sent = 0;
        for (var i = 0; i < MaxPerRound && ready.Count > 0; i++)
        {
            dbContext.ChangeTracker.Clear();
            var now = clock.UtcNow;
            var message = await dbContext.OutboxMessages
                .Where(m => m.Status == OutboxStatus.Waiting && m.NextAttemptAtUtc <= now && m.ExpiresAtUtc > now && ready.Contains(m.Channel))
                .OrderBy(m => m.NextAttemptAtUtc).ThenBy(m => m.CreatedAtUtc).FirstOrDefaultAsync(cancellationToken);
            if (message is null) break;

            (message.Attempts, message.NextAttemptAtUtc) = (message.Attempts + 1, now + Claim);
            try { await dbContext.SaveChangesAsync(cancellationToken); }
            catch (DbUpdateConcurrencyException) { continue; } // another server has it

            try
            {
                var done = await SendAsync(message, cancellationToken);
                (message.Status, message.Problem, message.FinishedAtUtc) = (done ? OutboxStatus.Sent : OutboxStatus.NotNeeded, null, clock.UtcNow);
                if (done) sent++;
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested && ex is not DbUpdateException)
            {
                var (problem, permanent, everybody) = Explain(ex);
                logger.LogWarning("A message ({Channel}, {Kind}) could not be sent at attempt {Attempt}: {Error}.", message.Channel, message.Kind, message.Attempts, ex.GetType().Name);
                message.Problem = problem;
                if (permanent || message.Attempts > Pauses.Length) (message.Status, message.FinishedAtUtc) = (OutboxStatus.Failed, clock.UtcNow);
                else message.NextAttemptAtUtc = clock.UtcNow + Pauses[message.Attempts - 1];
                if (everybody) ready.Remove(message.Channel); // the others would only wait for the same server
            }
            // What has left has left, also when the program is stopping.
            await dbContext.SaveChangesAsync(CancellationToken.None);
        }
        return sent;
    }

    private async Task GiveUpLateOnesAsync(CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        var late = await dbContext.OutboxMessages.Where(m => m.Status == OutboxStatus.Waiting && m.ExpiresAtUtc <= now && (m.Attempts == 0 || m.NextAttemptAtUtc <= now))
            .Take(MaxPerRound).ToListAsync(cancellationToken);
        foreach (var message in late)
            (message.Status, message.FinishedAtUtc, message.Problem) =
                (OutboxStatus.Failed, now, message.Problem is null ? "It could not be sent in time." : $"It could not be sent in time. {message.Problem}");
        try { await dbContext.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateConcurrencyException) { } // the next round sees what became of them
    }

    /// <summary>False when the message is no longer needed.</summary>
    private async Task<bool> SendAsync(OutboxMessage message, CancellationToken cancellationToken)
    {
        if (AccountMessageKind.All.Contains(message.Kind))
            return message.UserId is { } account && await accounts.DeliverAsync(message.Kind, account, message.Id, cancellationToken);

        // Read now: since it was written the appointment, the address or somebody's wishes may have changed.
        if (!(await dbContext.GetMessageChoicesAsync(cancellationToken)).Sends(message.Channel, message.Kind)) return false;
        string? address, phone = null;
        if (MessageTexts.IsAppointment(message.Kind))
        {
            var appointment = await dbContext.Appointments.AsNoTracking().Where(a => a.Id == message.SubjectId)
                .Select(a => new { a.Status, a.ScheduledAtUtc }).SingleOrDefaultAsync(cancellationToken);
            var holds = message.Kind == NotificationKind.AppointmentCancelled
                ? appointment is null || appointment.Status == AppointmentStatus.Cancelled
                : appointment is not null && AppointmentStatus.IsUpcoming(appointment.Status) && appointment.ScheduledAtUtc == message.AboutUtc;
            var patient = await dbContext.Patients.AsNoTracking().SingleOrDefaultAsync(p => p.Id == message.PatientId, cancellationToken);
            if (!holds || patient is null || (message.Channel == MessageChannel.Email ? patient.NoEmails : patient.NoSms)) return false;
            (address, phone) = (patient.Email, patient.PhoneNumber);
        }
        else
        {
            var user = await dbContext.Users.AsNoTracking().Include(u => u.LinkedPatient).SingleOrDefaultAsync(u => u.Id == message.UserId && u.IsActive, cancellationToken);
            if (user is null || user.LinkedPatient?.NoEmails == true) return false;
            address = user.Email;
        }

        var text = await dbContext.MessageTemplates.AsNoTracking().Where(t => t.Kind == message.Kind && t.Channel == message.Channel)
            .Select(t => new MessageText(t.Subject, t.Text)).SingleOrDefaultAsync(cancellationToken) ?? MessageTexts.BuiltIn(message.Kind, message.Channel);
        var values = Values(hospital, clock, site, message.AboutUtc, MessageTexts.IsAppointment(message.Kind) ? "/portal/appointments" : "/portal");
        var body = MessageTexts.Fill(text.Text, values);

        if (message.Channel == MessageChannel.Email)
        {
            if (!MailAddress.TryCreate(address, out var parsed) || parsed.Address != address.Trim()) throw new MessageRefusedException("This is not an email address. Correct it in the record.");
            await email.SendAsync(new EmailMessage(address.Trim(), MessageTexts.Fill(text.Subject ?? "{hospital}", values), body, message.Id), cancellationToken);
        }
        else
        {
            var number = smsOptions.Normalize(phone) ?? throw new MessageRefusedException("This is not a mobile number that can be used. Enter it with the country, for example +263 77 123 4567.");
            await sms.SendAsync(new SmsMessage(number, body, message.Id), cancellationToken);
        }
        return true;
    }

    internal static Dictionary<string, string?> Values(HospitalIdentity hospital, HospitalClock clock, AccountOptions site, DateTime? aboutUtc, string path) => new()
    {
        ["hospital"] = hospital.TradingName ?? hospital.Name,
        ["phone"] = hospital.Phone,
        ["link"] = site.SiteUrl is { } url ? new Uri(url, path).ToString() : null,
        ["date"] = aboutUtc is { } day ? clock.ToLocal(day).ToString($"dddd, {clock.LongDateFormat}") : null,
        ["time"] = aboutUtc is { } at ? clock.ToLocal(at).ToString(clock.TimeFormat) : null
    };

    /// <summary>In our own words: answers of a mail server can contain the address, and the exception its password.</summary>
    /// <returns>The problem, whether trying again is pointless, and whether the next message would meet it too.</returns>
    internal static (string Problem, bool Permanent, bool Everybody) Explain(Exception ex) => ex switch
    {
        MessageRefusedException refused => (refused.Message, true, false),
        MailKit.Net.Smtp.SmtpCommandException { ErrorCode: MailKit.Net.Smtp.SmtpErrorCode.RecipientNotAccepted } c when (int)c.StatusCode >= 500 =>
            ("The mail server refuses this address.", true, false),
        MailKit.Net.Smtp.SmtpCommandException { ErrorCode: MailKit.Net.Smtp.SmtpErrorCode.RecipientNotAccepted } => ("The mail server does not take mail for this address at the moment.", false, false),
        MailKit.Net.Smtp.SmtpCommandException => ("The mail server did not accept the message.", false, false),
        MailKit.Security.AuthenticationException => ("The mail server refused the sign-in. Check the email settings of the server.", false, true),
        MailKit.Security.SslHandshakeException or NotSupportedException => ("There was no secure connection to the mail server. Check the email settings of the server.", false, true),
        _ => ("The server that sends the messages could not be reached.", false, true)
    };
}
