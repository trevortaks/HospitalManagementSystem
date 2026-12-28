using HospitalMS.Business.Email;
using HospitalMS.Business.Models;
using HospitalMS.Common.Auth;
using HospitalMS.Data.Persistence;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace HospitalMS.Business.Services;

public interface IAccountRecoveryService
{
    /// <summary>Puts what <see cref="AccountMailQueue"/> was given into the outbox. Does nothing when there is nobody to send it to.</summary>
    Task QueueAsync(AccountMail mail, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sends a message of the outbox about an account. A link is made only now, so its secret is in no table. False when the message
    /// is no longer needed.
    /// </summary>
    Task<bool> DeliverAsync(string kind, Guid userId, Guid messageId, CancellationToken cancellationToken = default);

    /// <summary>A link an Admin asked for: sent, or returned as a secret to be handed over.</summary>
    Task<AdminResetResponse> CreateResetAsync(Guid userId, bool sendEmail, (Guid? Id, string? Username) by, CancellationToken cancellationToken = default);

    /// <summary>Sets a new password with the secret from a link, and ends all sessions of the account.</summary>
    Task ResetPasswordAsync(ResetPasswordRequest request, CancellationToken cancellationToken = default);

    /// <summary>Changes the password of someone who knows the present one. All other sessions end.</summary>
    Task<AuthResponse> ChangePasswordAsync(Guid userId, ChangePasswordRequest request, CancellationToken cancellationToken = default);

    Task VerifyEmailAsync(string token, CancellationToken cancellationToken = default);
}

public sealed class AccountRecoveryService(
    HospitalDbContext dbContext, IPasswordHasher passwordHasher, IJwtTokenProvider tokens, IOptions<JwtSettings> jwt,
    AccountOptions options, IEmailSender email, MessageSignal signal, HospitalIdentity hospital) : IAccountRecoveryService
{
    public const string ResetPath = "/auth/reset-password", VerifyPath = "/auth/verify-email";

    /// <summary>One address can belong to several accounts, for example of a family. Each gets a message of its own.</summary>
    private const int MaxAccountsPerAddress = 5;

    /// <summary>Whoever asks again and again only fills the owner's mailbox.</summary>
    private const int MaxEmailsPerHour = 3;

    private const string BadLink = "This link has expired or was already used. Ask for a new one.";

    public async Task QueueAsync(AccountMail mail, CancellationToken cancellationToken = default)
    {
        if (!email.IsConfigured) return;
        switch (mail.Kind)
        {
            case AccountMailKind.PasswordReset:
                var account = (mail.Account ?? "").Trim().ToLower();
                if (account.Length == 0) return;
                var users = await dbContext.Users.Where(u => u.IsActive && (u.Username.ToLower() == account || u.Email.ToLower() == account))
                    .OrderBy(u => u.CreatedAtUtc).Take(MaxAccountsPerAddress).Select(u => u.Id).ToListAsync(cancellationToken);
                foreach (var id in users) await AddAsync(AccountMessageKind.PasswordReset, id, TimeSpan.FromHours(1));
                break;

            case AccountMailKind.EmailVerification:
                if (options.Verification != EmailVerification.Off
                    && await dbContext.Users.AnyAsync(u => u.Id == mail.UserId && u.IsActive && u.EmailVerifiedAtUtc == null, cancellationToken))
                    await AddAsync(AccountMessageKind.EmailVerification, mail.UserId, TimeSpan.FromDays(1));
                break;
        }
        await dbContext.SaveChangesAsync(cancellationToken);

        async Task AddAsync(string kind, Guid userId, TimeSpan useful)
        {
            // Whoever presses the button again while the mail server is away still gets one message.
            if (!await dbContext.OutboxMessages.AnyAsync(m => m.UserId == userId && m.Kind == kind && m.Status == OutboxStatus.Waiting && m.Attempts > 0, cancellationToken))
                dbContext.AddAccountMessage(kind, NewKey(kind), userId, DateTime.UtcNow, useful);
        }
    }

    private static string NewKey(string kind) => $"{kind}:{Guid.NewGuid():N}";

    public async Task<bool> DeliverAsync(string kind, Guid userId, Guid messageId, CancellationToken cancellationToken = default)
    {
        var user = await dbContext.Users.SingleOrDefaultAsync(u => u.Id == userId, cancellationToken);
        switch (kind)
        {
            case AccountMessageKind.PasswordReset when user is { IsActive: true }:
                return await SendLinkAsync(user, AccountTokenPurpose.PasswordReset, (null, null), limited: true, messageId, cancellationToken) is not null;

            case AccountMessageKind.EmailVerification when user is { IsActive: true, EmailVerifiedAtUtc: null } && options.Verification != EmailVerification.Off:
                return await SendLinkAsync(user, AccountTokenPurpose.EmailVerification, null, limited: true, messageId, cancellationToken) is not null;

            case AccountMessageKind.PasswordChanged when user is not null:
                await email.SendAsync(new EmailMessage(user.Email, $"Your password was changed: {hospital.Name}",
                    $"The password of the account '{user.Username}' at {hospital.Name} was changed.\n\n"
                    + "If this was not you, contact the hospital at once.", messageId), cancellationToken);
                return true;

            default:
                return false;
        }
    }

    /// <summary>Saved with the new password itself, so the owner hears of it even when the mail server is away.</summary>
    private void TellAboutNewPassword(User user)
    {
        if (email.IsConfigured)
            dbContext.AddAccountMessage(AccountMessageKind.PasswordChanged, NewKey(AccountMessageKind.PasswordChanged), user.Id, DateTime.UtcNow, TimeSpan.FromDays(3));
    }

    public async Task<AdminResetResponse> CreateResetAsync(
        Guid userId, bool sendEmail, (Guid? Id, string? Username) by, CancellationToken cancellationToken = default)
    {
        var user = await dbContext.Users.FindAsync([userId], cancellationToken) ?? throw new KeyNotFoundException("There is no such account.");
        if (!user.IsActive) throw new InvalidOperationException("The account is not active. Activate it first.");

        if (sendEmail)
        {
            if (!email.IsConfigured) throw new InvalidOperationException("Email is not set up on this server.");
            try
            {
                return new AdminResetResponse(null, (await SendLinkAsync(user, AccountTokenPurpose.PasswordReset, by, limited: false, null, cancellationToken))!.Value);
            }
            catch (Exception ex) when (ex is not OperationCanceledException and not DbUpdateException)
            {
                throw new InvalidOperationException("The email could not be sent. Check the email settings of the server, or hand over a link instead.", ex);
            }
        }

        var (row, secret) = dbContext.AddAccountToken(user.Id, AccountTokenPurpose.PasswordReset, options.ResetLifetime);
        dbContext.AddAccountEvent(user, AuditAction.PasswordResetRequested, "Link to hand over", by);
        await dbContext.SaveChangesAsync(cancellationToken);
        return new AdminResetResponse(secret, row.ExpiresAtUtc!.Value);
    }

    public async Task ResetPasswordAsync(ResetPasswordRequest request, CancellationToken cancellationToken = default)
    {
        var userId = await dbContext.FindTokenOwnerAsync(request.Token, AccountTokenPurpose.PasswordReset, cancellationToken) ?? throw new ArgumentException(BadLink);
        await using var transaction = await dbContext.BeginLockedAsync([AccountParts.Lock(userId)], cancellationToken);
        var (user, token) = await TakeAsync(request.Token, AccountTokenPurpose.PasswordReset, cancellationToken);

        AccountRules.CheckPassword(user.Username, request.Password); // before the link is used up
        user.PasswordHash = passwordHasher.HashPassword(request.Password);
        if (token.Email is not null) user.EmailVerifiedAtUtc ??= DateTime.UtcNow; // the link came from that mailbox
        await dbContext.UseUpAsync(user.Id, AccountTokenPurpose.PasswordReset, cancellationToken);
        await dbContext.EndSessionsAsync(user, cancellationToken);
        dbContext.AddAccountEvent(user, AuditAction.PasswordReset);
        TellAboutNewPassword(user);
        await dbContext.SaveChangesAsync(cancellationToken);
        if (transaction is not null) await transaction.CommitAsync(cancellationToken);
        signal.Set();
    }

    public async Task<AuthResponse> ChangePasswordAsync(Guid userId, ChangePasswordRequest request, CancellationToken cancellationToken = default)
    {
        await using var transaction = await dbContext.BeginLockedAsync([AccountParts.Lock(userId)], cancellationToken);
        var user = await dbContext.Users.SingleAsync(u => u.Id == userId && u.IsActive, cancellationToken);
        if (string.IsNullOrWhiteSpace(request.CurrentPassword) || !passwordHasher.VerifyPassword(request.CurrentPassword, user.PasswordHash))
            throw new ArgumentException("Your present password is not right.");
        AccountRules.CheckPassword(user.Username, request.NewPassword);

        user.PasswordHash = passwordHasher.HashPassword(request.NewPassword);
        await dbContext.UseUpAsync(user.Id, AccountTokenPurpose.PasswordReset, cancellationToken);
        await dbContext.EndSessionsAsync(user, cancellationToken);
        dbContext.AddAccountEvent(user, AuditAction.PasswordChanged);
        TellAboutNewPassword(user);
        await dbContext.SaveChangesAsync(cancellationToken);
        if (transaction is not null) await transaction.CommitAsync(cancellationToken);
        signal.Set();
        return tokens.SignedIn(jwt.Value, user);
    }

    public async Task VerifyEmailAsync(string token, CancellationToken cancellationToken = default)
    {
        var userId = await dbContext.FindTokenOwnerAsync(token, AccountTokenPurpose.EmailVerification, cancellationToken) ?? throw new ArgumentException(BadLink);
        await using var transaction = await dbContext.BeginLockedAsync([AccountParts.Lock(userId)], cancellationToken);
        var (user, _) = await TakeAsync(token, AccountTokenPurpose.EmailVerification, cancellationToken);
        user.EmailVerifiedAtUtc ??= DateTime.UtcNow;
        await dbContext.UseUpAsync(user.Id, AccountTokenPurpose.EmailVerification, cancellationToken);
        dbContext.AddAccountEvent(user, AuditAction.EmailVerified);
        await dbContext.SaveChangesAsync(cancellationToken);
        if (transaction is not null) await transaction.CommitAsync(cancellationToken);
    }

    /// <summary>The account and the secret's row, read under the lock: of two requests with the same link one finds it used.</summary>
    private async Task<(User User, AccountToken Token)> TakeAsync(string secret, string purpose, CancellationToken cancellationToken)
    {
        var hash = OneTimeSecret.Hash(secret);
        var token = await AccountParts.Usable(dbContext.AccountTokens.Include(t => t.User), purpose).SingleOrDefaultAsync(t => t.TokenHash == hash, cancellationToken);
        // A link sent to an address the account no longer has must not open it.
        if (token is not { User: { IsActive: true } user } || (token.Email is not null && token.Email != user.Email)) throw new ArgumentException(BadLink);
        return (user, token);
    }

    /// <summary>Until when the link works; null when the account has had enough of them for now.</summary>
    private async Task<DateTime?> SendLinkAsync(
        User user, string purpose, (Guid? Id, string? Username)? by, bool limited, Guid? messageId, CancellationToken cancellationToken)
    {
        var hourAgo = DateTime.UtcNow.AddHours(-1);
        if (limited && await dbContext.AccountTokens.CountAsync(
                t => t.UserId == user.Id && t.Purpose == purpose && t.Email != null && t.CreatedAtUtc > hourAgo, cancellationToken) >= MaxEmailsPerHour)
            return null;

        var reset = purpose == AccountTokenPurpose.PasswordReset;
        var (row, secret) = dbContext.AddAccountToken(user.Id, purpose, reset ? options.ResetLifetime : options.VerificationLifetime, user.Email);
        if (reset) dbContext.AddAccountEvent(user, AuditAction.PasswordResetRequested, "Link by email", by);
        await dbContext.SaveChangesAsync(cancellationToken);

        try
        {
            await email.SendAsync(reset
                ? new EmailMessage(user.Email, $"Choose a new password: {hospital.Name}",
                    $"Someone asked for a new password for the account '{user.Username}' at {hospital.Name}.\n\n"
                    + $"To choose one, open this link within {Within(options.ResetLifetime)}. It works once.\n\n{options.Link(ResetPath, secret)}\n\n"
                    + "If this was not you, ignore this message. Your password stays as it is.", messageId)
                : new EmailMessage(user.Email, $"Confirm your email address: {hospital.Name}",
                    $"This address was given for the account '{user.Username}' at {hospital.Name}.\n\n"
                    + $"To confirm it, open this link within {Within(options.VerificationLifetime)}.\n\n{options.Link(VerifyPath, secret)}\n\n"
                    + "If you do not know this account, ignore this message.", messageId), cancellationToken);
        }
        catch
        {
            // Nobody has the link, and it must not count towards the hourly limit.
            dbContext.AccountTokens.Remove(row);
            await dbContext.SaveChangesAsync(CancellationToken.None);
            throw;
        }
        return row.ExpiresAtUtc;
    }

    private static string Within(TimeSpan time) =>
        time.TotalMinutes < 120 ? $"{time.TotalMinutes:0} minutes" : $"{Math.Floor(time.TotalHours):0} hours";
}
