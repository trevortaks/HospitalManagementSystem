using System.Text;

namespace HospitalMS.Common.Auth;

/// <summary>Minimum strength for account passwords.</summary>
public static class PasswordPolicy
{
    public const int MinLength = 8;

    /// <summary>BCrypt ignores everything after 72 bytes, so longer passwords would be silently cut.</summary>
    public const int MaxBytes = 72;

    public const string Description =
        "Password must be 8–72 characters and contain at least one letter and one digit.";

    public static bool IsSatisfiedBy(string? password) =>
        !string.IsNullOrEmpty(password)
        && password.Length >= MinLength
        && Encoding.UTF8.GetByteCount(password) <= MaxBytes
        && password.Any(char.IsLetter)
        && password.Any(char.IsDigit);
}
