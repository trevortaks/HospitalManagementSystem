using HospitalMS.Business.Models;
using HospitalMS.Common.Auth;
using HospitalMS.Data.Persistence;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace HospitalMS.Business.Services;

/// <summary>What the services around accounts have in common.</summary>
internal static class AccountParts
{
    /// <summary>Taken by whatever may take an administrator away, so that two of them cannot remove each other.</summary>
    public const string AdminsLock = "accounts:admins";

    /// <summary>Taken by whatever uses up a secret of an account or changes how it signs in.</summary>
    public static string Lock(Guid userId) => $"account:{userId}";

    public static AuthResponse SignedIn(this IJwtTokenProvider tokens, JwtSettings settings, User user) => new(
        Token: tokens.GenerateToken(user.Id.ToString(), user.Username, [user.Role],
            user.SessionStamp is { } stamp ? new Dictionary<string, string> { [IUserService.SessionStampClaim] = stamp.ToString() } : null),
        Username: user.Username,
        Role: user.Role,
        ExpiresAt: DateTime.UtcNow.AddMinutes(settings.ExpiryMinutes),
        UserId: user.Id);

    /// <summary>Adds an event to the history of an account; the caller saves. Never put a secret into the details.</summary>
    /// <param name="by">Who did it; the owner of the account when left out.</param>
    public static void AddAccountEvent(this HospitalDbContext db, User user, string action, string? details = null, (Guid? Id, string? Username)? by = null) =>
        db.AuditEntries.Add(new AuditEntry
        {
            EntityType = nameof(User),
            EntityId = user.Id,
            Action = action,
            Details = details,
            PerformedByUserId = by is { } actor ? actor.Id : user.Id,
            PerformedByUsername = by is { } named ? named.Username : user.Username
        });

    /// <summary>Adds a secret that works once and returns it; the caller saves. The database gets its hash only.</summary>
    public static (AccountToken Row, string Secret) AddAccountToken(this HospitalDbContext db, Guid userId, string purpose, TimeSpan lifetime, string? email = null)
    {
        var secret = OneTimeSecret.Create();
        var now = DateTime.UtcNow;
        var row = new AccountToken
        {
            UserId = userId, Purpose = purpose, TokenHash = OneTimeSecret.Hash(secret), Email = email, CreatedAtUtc = now, ExpiresAtUtc = now + lifetime
        };
        db.AccountTokens.Add(row);
        return (row, secret);
    }

    /// <summary>Whose secret this is, when it can still be used.</summary>
    public static Task<Guid?> FindTokenOwnerAsync(this HospitalDbContext db, string? secret, string purpose, CancellationToken cancellationToken)
    {
        var hash = OneTimeSecret.Hash(secret ?? "");
        return Usable(db.AccountTokens, purpose).Where(t => t.TokenHash == hash).Select(t => (Guid?)t.UserId).SingleOrDefaultAsync(cancellationToken);
    }

    public static IQueryable<AccountToken> Usable(IQueryable<AccountToken> tokens, string purpose)
    {
        var now = DateTime.UtcNow;
        return tokens.Where(t => t.Purpose == purpose && t.UsedAtUtc == null && (t.ExpiresAtUtc == null || t.ExpiresAtUtc > now));
    }

    /// <summary>Ends all sessions, and with them half-finished sign-ins; the caller saves.</summary>
    public static async Task EndSessionsAsync(this HospitalDbContext db, User user, CancellationToken cancellationToken)
    {
        user.SessionStamp = Guid.NewGuid();
        await db.UseUpAsync(user.Id, AccountTokenPurpose.SecondFactor, cancellationToken);
    }

    /// <summary>Makes the unused secrets of a kind useless; the caller saves.</summary>
    public static async Task UseUpAsync(this HospitalDbContext db, Guid userId, string purpose, CancellationToken cancellationToken)
    {
        foreach (var token in await db.AccountTokens.Where(t => t.UserId == userId && t.Purpose == purpose && t.UsedAtUtc == null).ToListAsync(cancellationToken))
            token.UsedAtUtc = DateTime.UtcNow;
    }
}
