using System.Net;
using System.Net.Sockets;
using System.Threading.RateLimiting;

namespace HospitalMS.Common.RateLimiting;

/// <summary>
/// Counts sign-in attempts per key (a username or a client address) in one-minute windows,
/// so that using up one key's attempts never affects another key.
/// </summary>
public sealed class SignInRateLimiter(int attemptsPerMinute) : IDisposable
{
    public const string PerUsernameSetting = "RateLimiting:SignInsPerMinutePerUsername";
    public const int DefaultPerUsername = 10;

    // Everyone in a hospital can share one public address, so this must leave room for a shift change.
    public const string PerAddressSetting = "RateLimiting:SignInsPerMinutePerAddress";
    public const int DefaultPerAddress = 100;

    /// <summary>Key of the separate limiter that counts new patient accounts per client address.</summary>
    public const string SignUpKey = "sign-up";
    public const string SignUpsPerAddressSetting = "RateLimiting:SignUpsPerMinutePerAddress";
    public const int DefaultSignUpsPerAddress = 5;

    /// <summary>Key of the separate limiter for forgotten passwords and links from emails, per client address.</summary>
    public const string RecoveryKey = "recovery";
    public const string RecoveriesPerAddressSetting = "RateLimiting:RecoveriesPerMinutePerAddress";
    public const int DefaultRecoveriesPerAddress = 10;

    // Longer than any stored username; stops huge submitted names from being kept in memory.
    private const int MaxUsernameKeyLength = 128;

    private readonly PartitionedRateLimiter<string> _limiter = PartitionedRateLimiter.Create<string, string>(
        key => RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = attemptsPerMinute,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0
        }));

    public bool TryAcquireForUsername(string? username) => TryAcquire(NormalizeUsername(username));

    public bool TryAcquireForAddress(IPAddress? address) => TryAcquire(NormalizeAddress(address));

    public void Dispose() => _limiter.Dispose();

    private bool TryAcquire(string key)
    {
        using var lease = _limiter.AttemptAcquire(key);
        return lease.IsAcquired;
    }

    private static string NormalizeUsername(string? username)
    {
        var key = (username ?? string.Empty).Trim();
        return (key.Length > MaxUsernameKeyLength ? key[..MaxUsernameKeyLength] : key).ToUpperInvariant();
    }

    private static string NormalizeAddress(IPAddress? address)
    {
        if (address is null)
        {
            return "unknown";
        }

        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        if (address.AddressFamily != AddressFamily.InterNetworkV6)
        {
            return address.ToString();
        }

        // One IPv6 client normally controls a whole /64, so count that as one address.
        var bytes = address.GetAddressBytes();
        Array.Clear(bytes, 8, 8);
        return new IPAddress(bytes).ToString();
    }
}
