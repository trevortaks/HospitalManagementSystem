namespace HospitalMS.Business.Services;

/// <summary>Sign-in refused because the account is locked after too many failed attempts.</summary>
public sealed class AccountLockedException(DateTime lockoutEndUtc)
    : UnauthorizedAccessException(Describe(lockoutEndUtc))
{
    public DateTime LockoutEndUtc { get; } = lockoutEndUtc;

    private static string Describe(DateTime lockoutEndUtc)
    {
        var minutes = Math.Max(1, (int)Math.Ceiling((lockoutEndUtc - DateTime.UtcNow).TotalMinutes));
        return $"Too many failed sign-in attempts. This account is locked; try again in {minutes} minute{(minutes == 1 ? "" : "s")}.";
    }
}
