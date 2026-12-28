using System.Security.Cryptography;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace HospitalMS.Common.Auth;

/// <summary>
/// The key that signs sign-in tokens. Whoever knows it can sign in as anyone, so it is never in the
/// repository: it comes from the environment, user secrets or another configuration provider.
/// </summary>
public static class JwtSecret
{
    public const string SettingName = $"{JwtSettings.SectionName}:{nameof(JwtSettings.Secret)}";

    // Placeholders that were published in this repository, so they protect nothing.
    private const string PublishedPrefix = "ChangeThisJwtSecret";

    /// <summary>
    /// Stops the application when no safe secret is configured. In Development a missing secret is replaced
    /// by a random one that lasts until the process ends, so a fresh clone runs without set-up.
    /// </summary>
    public static void EnsureUsable(IConfiguration configuration, IHostEnvironment environment)
    {
        var secret = configuration[SettingName];

        if (string.IsNullOrWhiteSpace(secret))
        {
            if (!environment.IsDevelopment())
                throw new InvalidOperationException(
                    $"{SettingName} is not set. Set the environment variable {JwtSettings.SectionName}__{nameof(JwtSettings.Secret)} to a random value of at least 32 characters.");

            configuration[SettingName] = Convert.ToHexString(RandomNumberGenerator.GetBytes(48));
        }
        else if (secret.StartsWith(PublishedPrefix, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"{SettingName} is the published example value. Replace it with a random one, for example from: openssl rand -hex 48");
        }
    }
}
