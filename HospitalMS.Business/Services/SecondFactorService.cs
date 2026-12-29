using System.Security.Cryptography;
using HospitalMS.Business.Models;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Constants;
using HospitalMS.Data.Persistence;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using OtpNet;

namespace HospitalMS.Business.Services;

public interface ISecondFactorService
{
    Task<MyAccount> GetMineAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<SecondFactorSetup> StartAsync(Guid userId, string password, CancellationToken cancellationToken = default);
    Task<SecondFactorEnabled> ConfirmAsync(Guid userId, string code, CancellationToken cancellationToken = default);
    Task DisableAsync(Guid userId, ProveSecondFactorRequest proof, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<string>> ReplaceRecoveryCodesAsync(Guid userId, ProveSecondFactorRequest proof, CancellationToken cancellationToken = default);

    /// <summary>Finishes signing in. Throws <see cref="UnauthorizedAccessException"/> for a wrong code and <see cref="TimeoutException"/> when the first step has to be repeated.</summary>
    Task<AuthResponse> SignInAsync(SecondFactorRequest request, CancellationToken cancellationToken = default);
}

/// <summary>Codes of an authenticator app (TOTP, RFC 6238) as a second step of signing in. Each staff member decides; nobody has to.</summary>
public sealed class SecondFactorService(
    HospitalDbContext dbContext, IPasswordHasher passwordHasher, IJwtTokenProvider tokens, IOptions<JwtSettings> jwt,
    AccountOptions options, HospitalIdentity hospital) : ISecondFactorService
{
    public static readonly TimeSpan SignInTime = TimeSpan.FromMinutes(5);
    private const int SecretBytes = 20; // as RFC 4226 recommends for SHA-1, which is what authenticator apps support
    private const int RecoveryCodeCount = 10, RecoveryCodeBytes = 10;
    private const int MaxTriesPerSignIn = 5, MaxTriesPerHour = 10;

    // The app's clock may be one step of 30 seconds off.
    private static readonly VerificationWindow Window = new(previous: 1, future: 1);

    private const string TooMany = "Too many wrong codes. Wait an hour, or ask an administrator.";

    public async Task<MyAccount> GetMineAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await dbContext.Users.AsNoTracking().SingleAsync(u => u.Id == userId, cancellationToken);
        var since = await dbContext.UserAuthenticators.Where(a => a.UserId == userId).Select(a => a.EnabledAtUtc).SingleOrDefaultAsync(cancellationToken);
        var codes = await AccountParts.Usable(dbContext.AccountTokens, AccountTokenPurpose.RecoveryCode).CountAsync(t => t.UserId == userId, cancellationToken);
        return new MyAccount(user.Username, user.Email, user.Role, user.EmailVerifiedAtUtc,
            CanVerifyEmail: options.Verification != EmailVerification.Off && user.EmailVerifiedAtUtc is null,
            MustVerifyEmail: options.Verification == EmailVerification.Required && user is { EmailVerifiedAtUtc: null, Role: UserRoles.Patient, LinkedPatientId: null },
            SecondFactorOffered: IsOffered(user), since, codes);
    }

    public async Task<SecondFactorSetup> StartAsync(Guid userId, string password, CancellationToken cancellationToken = default)
    {
        await using var transaction = await dbContext.BeginLockedAsync([AccountParts.Lock(userId)], cancellationToken);
        var user = await GetUserAsync(userId, cancellationToken);
        if (!IsOffered(user) || options.MfaKey is not { } key) throw new InvalidOperationException("Codes of an authenticator app are not available for this account.");
        CheckPassword(user, password);

        var authenticator = await dbContext.UserAuthenticators.FindAsync([userId], cancellationToken);
        if (authenticator?.EnabledAtUtc is not null) throw new InvalidOperationException("The authenticator app is already set up.");
        if (authenticator is null) dbContext.UserAuthenticators.Add(authenticator = new UserAuthenticator { UserId = userId });

        var secret = KeyGeneration.GenerateRandomKey(SecretBytes);
        authenticator.Secret = SecretBox.Seal(key, secret, userId);
        authenticator.CreatedAtUtc = DateTime.UtcNow;
        await dbContext.SaveChangesAsync(cancellationToken);
        if (transaction is not null) await transaction.CommitAsync(cancellationToken);

        var text = Base32Encoding.ToString(secret).TrimEnd('=');
        return new SecondFactorSetup(text, new OtpUri(OtpType.Totp, text, user.Username, hospital.Name).ToString());
    }

    public async Task<SecondFactorEnabled> ConfirmAsync(Guid userId, string code, CancellationToken cancellationToken = default)
    {
        await using var transaction = await dbContext.BeginLockedAsync([AccountParts.Lock(userId)], cancellationToken);
        var user = await GetUserAsync(userId, cancellationToken);
        var authenticator = await dbContext.UserAuthenticators.FindAsync([userId], cancellationToken);
        if (authenticator is null) throw new InvalidOperationException("Start setting up the authenticator app first.");
        if (authenticator.EnabledAtUtc is not null) throw new InvalidOperationException("The authenticator app is already set up.");
        if (!TakeAppCode(authenticator, Normalize(code))) throw new ArgumentException("The code is not right. Check that the clock of your phone is correct.");

        authenticator.EnabledAtUtc = DateTime.UtcNow;
        var codes = await AddRecoveryCodesAsync(userId, cancellationToken);
        await dbContext.EndSessionsAsync(user, cancellationToken); // whoever is signed in elsewhere did not show a code
        dbContext.AddAccountEvent(user, AuditAction.SecondFactorEnabled);
        await dbContext.SaveChangesAsync(cancellationToken);
        if (transaction is not null) await transaction.CommitAsync(cancellationToken);
        return new SecondFactorEnabled(codes, tokens.SignedIn(jwt.Value, user));
    }

    public Task DisableAsync(Guid userId, ProveSecondFactorRequest proof, CancellationToken cancellationToken = default) =>
        ProveAsync(userId, proof, async (user, authenticator) =>
        {
            dbContext.UserAuthenticators.Remove(authenticator);
            await dbContext.UseUpAsync(userId, AccountTokenPurpose.RecoveryCode, cancellationToken);
            dbContext.AddAccountEvent(user, AuditAction.SecondFactorDisabled);
            return true;
        }, cancellationToken);

    public Task<IReadOnlyList<string>> ReplaceRecoveryCodesAsync(Guid userId, ProveSecondFactorRequest proof, CancellationToken cancellationToken = default) =>
        ProveAsync(userId, proof, async (user, _) =>
        {
            var codes = await AddRecoveryCodesAsync(userId, cancellationToken);
            dbContext.AddAccountEvent(user, AuditAction.RecoveryCodesReplaced);
            return codes;
        }, cancellationToken);

    public async Task<AuthResponse> SignInAsync(SecondFactorRequest request, CancellationToken cancellationToken = default)
    {
        const string startAgain = "Signing in took too long. Enter your password again.";
        var userId = await dbContext.FindTokenOwnerAsync(request.Token, AccountTokenPurpose.SecondFactor, cancellationToken) ?? throw new TimeoutException(startAgain);
        await using var transaction = await dbContext.BeginLockedAsync([AccountParts.Lock(userId)], cancellationToken);

        var hash = OneTimeSecret.Hash(request.Token);
        var step = await AccountParts.Usable(dbContext.AccountTokens, AccountTokenPurpose.SecondFactor).SingleOrDefaultAsync(t => t.TokenHash == hash, cancellationToken);
        var user = await dbContext.Users.SingleOrDefaultAsync(u => u.Id == userId && u.IsActive, cancellationToken);
        var authenticator = await dbContext.UserAuthenticators.FindAsync([userId], cancellationToken);
        if (step is null || user is null || authenticator is not { EnabledAtUtc: not null }) throw new TimeoutException(startAgain);
        if (step.FailedAttempts >= MaxTriesPerSignIn) throw new TimeoutException("Too many wrong codes. Enter your password again.");
        await CheckTriesAsync(userId, cancellationToken);

        var accepted = await TakeCodeAsync(user, authenticator, request.Code, cancellationToken);
        if (accepted)
        {
            step.UsedAtUtc = DateTime.UtcNow;
            dbContext.AddAccountEvent(user, AuditAction.LoggedIn, "With a second step");
        }
        else
        {
            step.FailedAttempts++;
            dbContext.AddAccountEvent(user, AuditAction.SecondFactorFailed);
        }
        await dbContext.SaveChangesAsync(cancellationToken);
        if (transaction is not null) await transaction.CommitAsync(cancellationToken);
        return accepted ? tokens.SignedIn(jwt.Value, user) : throw new UnauthorizedAccessException("The code is not right.");
    }

    private bool IsOffered(User user) => options.MfaKey is not null && user.Role != UserRoles.Patient;

    private Task<User> GetUserAsync(Guid userId, CancellationToken cancellationToken) =>
        dbContext.Users.SingleAsync(u => u.Id == userId && u.IsActive, cancellationToken);

    private void CheckPassword(User user, string? password)
    {
        if (string.IsNullOrWhiteSpace(password) || !passwordHasher.VerifyPassword(password, user.PasswordHash)) throw new ArgumentException("Your password is not right.");
    }

    private async Task<T> ProveAsync<T>(
        Guid userId, ProveSecondFactorRequest proof, Func<User, UserAuthenticator, Task<T>> change, CancellationToken cancellationToken)
    {
        await using var transaction = await dbContext.BeginLockedAsync([AccountParts.Lock(userId)], cancellationToken);
        var user = await GetUserAsync(userId, cancellationToken);
        var authenticator = await dbContext.UserAuthenticators.FindAsync([userId], cancellationToken);
        if (authenticator is not { EnabledAtUtc: not null }) throw new InvalidOperationException("The authenticator app is not set up.");
        CheckPassword(user, proof.Password);
        await CheckTriesAsync(userId, cancellationToken);

        var accepted = await TakeCodeAsync(user, authenticator, proof.Code, cancellationToken);
        T? result = default;
        if (accepted) result = await change(user, authenticator);
        else
        {
            // Counted like a wrong code while signing in; the secret itself is thrown away.
            dbContext.AddAccountToken(userId, AccountTokenPurpose.SecondFactor, TimeSpan.Zero).Row.FailedAttempts = 1;
            dbContext.AddAccountEvent(user, AuditAction.SecondFactorFailed);
        }
        await dbContext.SaveChangesAsync(cancellationToken);
        if (transaction is not null) await transaction.CommitAsync(cancellationToken);
        return accepted && result is not null ? result : throw new ArgumentException("The code is not right.");
    }

    /// <summary>Someone who knows the password must not be able to try codes until one fits.</summary>
    private async Task CheckTriesAsync(Guid userId, CancellationToken cancellationToken)
    {
        var hourAgo = DateTime.UtcNow.AddHours(-1);
        if (await dbContext.AccountTokens.Where(t => t.UserId == userId && t.Purpose == AccountTokenPurpose.SecondFactor && t.CreatedAtUtc > hourAgo)
                .SumAsync(t => t.FailedAttempts, cancellationToken) >= MaxTriesPerHour)
            throw new InvalidOperationException(TooMany);
    }

    /// <summary>Accepts a code of the app or a recovery code, and uses it up; the caller saves.</summary>
    private async Task<bool> TakeCodeAsync(User user, UserAuthenticator authenticator, string? code, CancellationToken cancellationToken)
    {
        var text = Normalize(code);
        if (text.Length == 6) return TakeAppCode(authenticator, text);

        var hash = OneTimeSecret.Hash(text);
        var recovery = await AccountParts.Usable(dbContext.AccountTokens, AccountTokenPurpose.RecoveryCode)
            .SingleOrDefaultAsync(t => t.UserId == user.Id && t.TokenHash == hash, cancellationToken);
        if (recovery is null) return false;
        recovery.UsedAtUtc = DateTime.UtcNow;
        dbContext.AddAccountEvent(user, AuditAction.RecoveryCodeUsed);
        return true;
    }

    private bool TakeAppCode(UserAuthenticator authenticator, string code)
    {
        // Without the key (removed from the settings, or another one) only recovery codes and an Admin help.
        if (options.MfaKey is not { } key || SecretBox.Open(key, authenticator.Secret, authenticator.UserId) is not { } secret) return false;
        if (!new Totp(secret).VerifyTotp(code, out var step, Window) || step <= authenticator.LastStep) return false;
        authenticator.LastStep = step;
        return true;
    }

    private async Task<IReadOnlyList<string>> AddRecoveryCodesAsync(Guid userId, CancellationToken cancellationToken)
    {
        await dbContext.UseUpAsync(userId, AccountTokenPurpose.RecoveryCode, cancellationToken);
        var codes = Enumerable.Range(0, RecoveryCodeCount).Select(_ => Base32Encoding.ToString(RandomNumberGenerator.GetBytes(RecoveryCodeBytes))).ToArray();
        dbContext.AccountTokens.AddRange(codes.Select(c => new AccountToken
        {
            UserId = userId, Purpose = AccountTokenPurpose.RecoveryCode, TokenHash = OneTimeSecret.Hash(c)
        }));
        return [.. codes.Select(c => string.Join('-', c.Chunk(4).Select(part => new string(part))))];
    }

    private static string Normalize(string? code) => new([.. (code ?? "").Where(char.IsLetterOrDigit).Take(64).Select(char.ToUpperInvariant)]);
}

/// <summary>Encrypts small secrets with AES-GCM. Bound to the account, so a row cannot be moved to another one.</summary>
public static class SecretBox
{
    private const int NonceBytes = 12, TagBytes = 16;

    public static string Seal(byte[] key, byte[] secret, Guid owner)
    {
        var box = new byte[NonceBytes + TagBytes + secret.Length];
        RandomNumberGenerator.Fill(box.AsSpan(0, NonceBytes));
        using var aes = new AesGcm(key, TagBytes);
        aes.Encrypt(box.AsSpan(0, NonceBytes), secret, box.AsSpan(NonceBytes + TagBytes), box.AsSpan(NonceBytes, TagBytes), owner.ToByteArray());
        return Convert.ToBase64String(box);
    }

    /// <summary>Null when it was sealed with another key, for another owner, or changed.</summary>
    public static byte[]? Open(byte[] key, string sealedSecret, Guid owner)
    {
        try
        {
            var box = Convert.FromBase64String(sealedSecret);
            if (box.Length <= NonceBytes + TagBytes) return null;
            var secret = new byte[box.Length - NonceBytes - TagBytes];
            using var aes = new AesGcm(key, TagBytes);
            aes.Decrypt(box.AsSpan(0, NonceBytes), box.AsSpan(NonceBytes + TagBytes), box.AsSpan(NonceBytes, TagBytes), secret, owner.ToByteArray());
            return secret;
        }
        catch (Exception ex) when (ex is CryptographicException or FormatException)
        {
            return null;
        }
    }
}
