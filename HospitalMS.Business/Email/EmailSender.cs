using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace HospitalMS.Business.Email;

/// <param name="Id">The same for every attempt, so that mailboxes can recognise a repetition.</param>
public sealed record EmailMessage(string To, string Subject, string Text, Guid? Id = null);

/// <summary>The message can never be delivered as it is. The text is shown to Admins, so it must not contain the address.</summary>
public sealed class MessageRefusedException(string problem) : Exception(problem);

public interface IEmailSender
{
    bool IsConfigured { get; }

    /// <summary>Throws when the message was not accepted. Neither the message nor the address may be logged.</summary>
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default);
}

public sealed class EmailSender(EmailOptions options) : IEmailSender
{
    private const int TimeoutMilliseconds = 15_000;

    public bool IsConfigured => options.Provider != EmailProvider.Off;

    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        var mail = new MimeMessage { Subject = message.Subject, Body = new TextPart("plain") { Text = message.Text } };
        mail.From.Add(MailboxAddress.Parse(options.From));
        mail.To.Add(new MailboxAddress(null, message.To));
        if (message.Id is { } id) mail.MessageId = $"{id:N}@{MailboxAddress.Parse(options.From).Domain}";
        mail.Headers.Add("Auto-Submitted", "auto-generated"); // no out-of-office answers

        switch (options.Provider)
        {
            case EmailProvider.Folder:
                Directory.CreateDirectory(options.Folder);
                await mail.WriteToAsync(Path.Combine(options.Folder, $"{DateTime.UtcNow:yyyyMMddHHmmssfff}-{Guid.NewGuid():N}.eml"), cancellationToken);
                break;
            case EmailProvider.Smtp:
                using (var client = new SmtpClient { Timeout = TimeoutMilliseconds })
                {
                    await client.ConnectAsync(options.Host, options.Port, options.Security switch
                    {
                        SmtpSecurity.Tls => SecureSocketOptions.SslOnConnect,
                        SmtpSecurity.None => SecureSocketOptions.None,
                        _ => SecureSocketOptions.StartTls // not "when available": the links must not travel in the open
                    }, cancellationToken);
                    if (options.Username is not null) await client.AuthenticateAsync(options.Username, options.Password ?? "", cancellationToken);
                    await client.SendAsync(new SendRequest(mail), cancellationToken);
                    await client.DisconnectAsync(true, cancellationToken);
                }
                break;
            default:
                throw new InvalidOperationException("Email is not set up.");
        }
    }
}
