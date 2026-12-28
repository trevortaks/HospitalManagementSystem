using System.Buffers.Text;
using System.Security.Cryptography;
using HospitalMS.Business.Email;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace HospitalMS.Business;

public enum EmailVerification
{
    Off,

    /// <summary>New accounts are asked to confirm their address. Nothing depends on it.</summary>
    Invite,

    /// <summary>
    /// As <see cref="Invite"/>, and a patient has to confirm before asking to be connected to a record. Nobody is kept from
    /// signing in, and patients who are connected already keep their records.
    /// </summary>
    Required
}

/// <summary>What the operator decided about accounts. Without any setting everything works as it did before.</summary>
public sealed record AccountOptions(
    Uri? SiteUrl = null, bool EmailReady = false, TimeSpan ResetLifetime = default, TimeSpan VerificationLifetime = default,
    EmailVerification Verification = EmailVerification.Off, byte[]? MfaKey = null)
{
    public const string Section = "Accounts";
    private const int DefaultResetMinutes = 60, DefaultVerificationHours = 48;
    private const int MfaKeyBytes = 32;

    public override string ToString() => $"{SiteUrl} {Verification}";

    /// <summary>The address of a page with the secret behind the '#': browsers do not send that part, so it is in no server's log.</summary>
    public string Link(string path, string token) => $"{new Uri(SiteUrl ?? throw new InvalidOperationException("The site's address is not set up."), path)}#{token}";

    public static AccountOptions FromConfiguration(IConfiguration configuration, IHostEnvironment environment, EmailOptions email)
    {
        string? Read(string name) => configuration[$"{Section}:{name}"] is { } v && !string.IsNullOrWhiteSpace(v) ? v.Trim() : null;
        int Number(string name, int otherwise, int min, int max) =>
            Read(name) is not { } text ? otherwise
            : int.TryParse(text, out var number) && number >= min && number <= max ? number
            : throw Wrong(name, $"must be a number from {min} to {max}");

        Uri? site = null;
        if (Read("SiteUrl") is { } url && (!Uri.TryCreate(url, UriKind.Absolute, out site)
            || !(site.Scheme == Uri.UriSchemeHttps || (site.Scheme == Uri.UriSchemeHttp && environment.IsDevelopment()))))
            throw Wrong("SiteUrl", "must be the https address of the site");

        // Links must not be built from what a request says the address is: that would let anyone choose where they lead.
        if (email.Provider != EmailProvider.Off && site is null) throw Wrong("SiteUrl", "is needed for the links in emails");

        var verification = EmailVerification.Off;
        if (Read("EmailVerification") is { } mode && !(Enum.TryParse(mode, ignoreCase: true, out verification) && Enum.IsDefined(verification)))
            throw Wrong("EmailVerification", $"must be one of {string.Join(", ", Enum.GetNames<EmailVerification>())}");
        if (verification != EmailVerification.Off && email.Provider == EmailProvider.Off)
            throw Wrong("EmailVerification", "needs email to be set up");

        byte[]? key = null;
        if (Read("MfaKey") is { } encoded)
        {
            key = new byte[MfaKeyBytes];
            if (!Convert.TryFromBase64String(encoded, key, out var length) || length != MfaKeyBytes)
                throw Wrong("MfaKey", $"must be {MfaKeyBytes} random bytes in Base64");
        }

        return new AccountOptions(site, email.Provider != EmailProvider.Off,
            TimeSpan.FromMinutes(Number("ResetMinutes", DefaultResetMinutes, 5, 1440)),
            TimeSpan.FromHours(Number("VerificationHours", DefaultVerificationHours, 1, 720)), verification, key);
    }

    private static InvalidOperationException Wrong(string name, string problem) => new($"The setting {Section}:{name} {problem}.");
}

/// <summary>Random secrets that are handed out once and stored as a hash.</summary>
public static class OneTimeSecret
{
    public static string Create() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));

    // The secrets are random and long, so a plain hash is enough: there is nothing to guess.
    public static string Hash(string secret) => Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(secret)));
}
