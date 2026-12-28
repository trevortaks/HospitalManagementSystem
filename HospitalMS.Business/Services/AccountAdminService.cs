using HospitalMS.Business.Email;
using HospitalMS.Business.Models;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Constants;
using HospitalMS.Data.Persistence;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace HospitalMS.Business.Services;

public interface IAccountAdminService
{
    Task<PagedResult<AccountRow>> SearchAsync(AccountQuery query, CancellationToken cancellationToken = default);
    Task<AccountDetails?> GetAsync(Guid id, CancellationToken cancellationToken = default);
    Task ChangeEmailAsync(Guid id, string email, CancellationToken cancellationToken = default);

    /// <summary>Signs the account out everywhere and switches a doctor's calendar link off. The account stays active.</summary>
    Task EndSessionsAsync(Guid id, CancellationToken cancellationToken = default);
    Task<AdminResetResponse> ResetPasswordAsync(Guid id, bool sendEmail, CancellationToken cancellationToken = default);

    /// <summary>For someone who lost both the phone and the recovery codes.</summary>
    Task ResetSecondFactorAsync(Guid id, CancellationToken cancellationToken = default);
}

/// <summary>What Admins do with the accounts of others. Creating, profiles and activation are in <see cref="UserService"/>.</summary>
public sealed class AccountAdminService(
    HospitalDbContext dbContext, ICurrentUser currentUser, IAccountRecoveryService recovery, IEmailSender email, AccountMailQueue mail) : IAccountAdminService
{
    public async Task<PagedResult<AccountRow>> SearchAsync(AccountQuery query, CancellationToken cancellationToken = default)
    {
        var users = dbContext.Users.AsNoTracking();
        foreach (var word in Paging.Words(query.Text))
            users = users.Where(u => u.Username.ToLower().Contains(word) || u.Email.ToLower().Contains(word)
                || (u.FirstName != null && u.FirstName.ToLower().Contains(word)) || (u.LastName != null && u.LastName.ToLower().Contains(word)));
        if (!string.IsNullOrEmpty(query.Role)) users = users.Where(u => u.Role == query.Role);
        if (query.Active is { } active) users = users.Where(u => u.IsActive == active);

        var page = await users.OrderBy(u => u.Username).ToPageAsync(query.Page, query.PageSize, u => u, cancellationToken);
        return new PagedResult<AccountRow>(await ToRowsAsync(page.Items, cancellationToken), page.Total, page.Page, page.PageSize);
    }

    public async Task<AccountDetails?> GetAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var user = await dbContext.Users.AsNoTracking().Include(u => u.LinkedPatient).SingleOrDefaultAsync(u => u.Id == id, cancellationToken);
        if (user is null) return null;
        var lastSignIn = await dbContext.AuditEntries
            .Where(a => a.PerformedByUserId == id && a.EntityType == nameof(User) && a.Action == AuditAction.LoggedIn)
            .MaxAsync(a => (DateTime?)a.PerformedAtUtc, cancellationToken);
        var codes = await AccountParts.Usable(dbContext.AccountTokens, AccountTokenPurpose.RecoveryCode).CountAsync(t => t.UserId == id, cancellationToken);
        return new AccountDetails((await ToRowsAsync([user], cancellationToken))[0], UserService.ToSummary(user),
            user.LinkedPatientId, user.LinkedPatient?.MedicalRecordNumber, lastSignIn, codes, email.IsConfigured);
    }

    public async Task ChangeEmailAsync(Guid id, string address, CancellationToken cancellationToken = default)
    {
        AccountRules.CheckEmail(address?.Trim());
        var user = await FindAsync(id, cancellationToken);
        if (user.Email == address!.Trim()) return;
        user.Email = address.Trim();
        user.EmailVerifiedAtUtc = null;
        await dbContext.SaveChangesAsync(cancellationToken);
        mail.Add(new AccountMail(AccountMailKind.EmailVerification, UserId: id));
    }

    public async Task EndSessionsAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await using var transaction = await dbContext.BeginLockedAsync([AccountParts.Lock(id)], cancellationToken);
        var user = await FindAsync(id, cancellationToken);
        await dbContext.EndSessionsAsync(user, cancellationToken);
        user.CalendarFeedTokenHash = null;
        dbContext.AddAccountEvent(user, AuditAction.SessionsEnded, by: await MeAsync(cancellationToken));
        await dbContext.SaveChangesAsync(cancellationToken);
        if (transaction is not null) await transaction.CommitAsync(cancellationToken);
    }

    public async Task<AdminResetResponse> ResetPasswordAsync(Guid id, bool sendEmail, CancellationToken cancellationToken = default) =>
        await recovery.CreateResetAsync(id, sendEmail, await MeAsync(cancellationToken), cancellationToken);

    public async Task ResetSecondFactorAsync(Guid id, CancellationToken cancellationToken = default)
    {
        // Otherwise an open browser would be enough to remove an Admin's own protection.
        if (id == currentUser.Id) throw new InvalidOperationException("Use 'My account' for your own authenticator app.");
        if (!await ResetSecondFactorAsync(dbContext, id, await MeAsync(cancellationToken), cancellationToken))
            throw new InvalidOperationException("The authenticator app is not set up.");
    }

    /// <summary>Also behind the operator's command, for a hospital whose only Admin is locked out.</summary>
    public static async Task<bool> ResetSecondFactorAsync(
        HospitalDbContext dbContext, Guid id, (Guid? Id, string? Username) by, CancellationToken cancellationToken)
    {
        await using var transaction = await dbContext.BeginLockedAsync([AccountParts.Lock(id)], cancellationToken);
        var user = await dbContext.Users.FindAsync([id], cancellationToken) ?? throw new KeyNotFoundException("There is no such account.");
        if (await dbContext.UserAuthenticators.FindAsync([id], cancellationToken) is not { } authenticator) return false;
        dbContext.UserAuthenticators.Remove(authenticator);
        await dbContext.UseUpAsync(id, AccountTokenPurpose.RecoveryCode, cancellationToken);
        await dbContext.EndSessionsAsync(user, cancellationToken);
        dbContext.AddAccountEvent(user, AuditAction.SecondFactorReset, by: by);
        await dbContext.SaveChangesAsync(cancellationToken);
        if (transaction is not null) await transaction.CommitAsync(cancellationToken);
        return true;
    }

    private async Task<User> FindAsync(Guid id, CancellationToken cancellationToken) =>
        await dbContext.Users.FindAsync([id], cancellationToken) ?? throw new KeyNotFoundException("There is no such account.");

    private async Task<(Guid? Id, string? Username)> MeAsync(CancellationToken cancellationToken) =>
        (currentUser.Id, await dbContext.Users.Where(u => u.Id == currentUser.Id).Select(u => u.Username).SingleOrDefaultAsync(cancellationToken));

    private async Task<IReadOnlyList<AccountRow>> ToRowsAsync(IReadOnlyList<User> users, CancellationToken cancellationToken)
    {
        var ids = users.Select(u => u.Id).ToArray();
        var protectedIds = await dbContext.UserAuthenticators.Where(a => ids.Contains(a.UserId) && a.EnabledAtUtc != null).Select(a => a.UserId).ToListAsync(cancellationToken);
        var waiting = await dbContext.PatientLinkRequests.Where(r => ids.Contains(r.UserId) && r.Status == PatientLinkStatus.Pending).Select(r => r.UserId).ToListAsync(cancellationToken);
        return [.. users.Select(u => new AccountRow(
            u.Id, u.Username, $"{u.FirstName} {u.LastName}".Trim(), u.Email, u.Role, u.IsActive, u.CreatedAtUtc, u.EmailVerifiedAtUtc, protectedIds.Contains(u.Id),
            u.Role != UserRoles.Patient ? null : u.LinkedPatientId is not null ? RecordLink.Linked : waiting.Contains(u.Id) ? RecordLink.Requested : RecordLink.None))];
    }
}
