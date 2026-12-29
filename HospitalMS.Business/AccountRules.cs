using System.ComponentModel.DataAnnotations;
using System.Text;

namespace HospitalMS.Business;

/// <summary>What a new account's user name, email and password must look like, whoever creates it.</summary>
public static class AccountRules
{
    public const int MinPasswordLength = 10;
    public const int MaxUsernameLength = 100;
    public const int MaxEmailLength = 256;

    // BCrypt ignores everything after this many bytes, so a longer password would be weaker than it looks.
    private const int MaxPasswordBytes = 72;
    private const int MinUsernameLength = 3;

    private static readonly EmailAddressAttribute EmailFormat = new();

    /// <summary>Throws <see cref="ArgumentException"/> with a message for the person filling in the form.</summary>
    public static void Check(string? username, string? email, string? password)
    {
        if (username is null || username.Length is < MinUsernameLength or > MaxUsernameLength || username.Any(char.IsWhiteSpace))
            throw new ArgumentException($"The username must be {MinUsernameLength} to {MaxUsernameLength} characters long, without spaces.");

        CheckEmail(email);
        CheckPassword(username, password);
    }

    public static void CheckEmail(string? email)
    {
        if (string.IsNullOrWhiteSpace(email) || email.Length > MaxEmailLength || !EmailFormat.IsValid(email))
            throw new ArgumentException("Enter a valid email address.");
    }

    public static void CheckPassword(string username, string? password)
    {
        if (string.IsNullOrWhiteSpace(password) || password.Length < MinPasswordLength)
            throw new ArgumentException($"The password must be at least {MinPasswordLength} characters long.");
        if (Encoding.UTF8.GetByteCount(password) > MaxPasswordBytes)
            throw new ArgumentException($"The password must be at most {MaxPasswordBytes} characters long.");
        if (password.Contains(username, StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("The password must not contain the username.");
    }
}
