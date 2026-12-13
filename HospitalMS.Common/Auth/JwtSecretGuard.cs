namespace HospitalMS.Common.Auth;

/// <summary>
/// Refuses to run outside Development with a JWT signing secret that is published in this
/// repository. Anyone who has read the repository could otherwise forge tokens for any role.
/// </summary>
public static class JwtSecretGuard
{
    private static readonly string[] PublishedSecrets =
    [
        "ChangeThisJwtSecretInProduction1234567890",
        "DevelopmentOnlyJwtSecret-NotForProduction-0123456789"
    ];

    public static bool IsPublishedSecret(string? secret) =>
        !string.IsNullOrWhiteSpace(secret)
        && PublishedSecrets.Contains(secret.Trim(), StringComparer.Ordinal);

    public static void EnsureSafe(string? secret, bool isDevelopment)
    {
        if (isDevelopment)
            return;

        if (string.IsNullOrWhiteSpace(secret))
            throw new InvalidOperationException(
                "JwtSettings:Secret is not set. Set it (for example with the JwtSettings__Secret " +
                "environment variable) to a random value of at least 32 characters.");

        if (IsPublishedSecret(secret))
            throw new InvalidOperationException(
                "JwtSettings:Secret is a sample value published in the repository and cannot be used " +
                "outside Development. Set JwtSettings__Secret to your own random value of at least 32 characters.");
    }
}
