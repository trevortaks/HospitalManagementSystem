using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace HospitalMS.Common.Auth;

/// <summary>
/// Creating the first Admin needs no account, so it needs proof that the visitor runs the server: the
/// value of <c>Setup:AdminToken</c>. Without that setting it is only possible in Development.
/// </summary>
public sealed class AdminSetupGate(IConfiguration configuration, IHostEnvironment environment)
{
    public const string SettingName = "Setup:AdminToken";

    public bool Allows(string? token)
    {
        var expected = configuration[SettingName];
        if (string.IsNullOrWhiteSpace(expected)) return environment.IsDevelopment();

        // Hashing gives both sides one length, which FixedTimeEquals needs.
        return CryptographicOperations.FixedTimeEquals(Hash(token ?? string.Empty), Hash(expected));
    }

    private static byte[] Hash(string value) => SHA256.HashData(Encoding.UTF8.GetBytes(value));
}
