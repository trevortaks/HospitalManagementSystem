using System.ComponentModel.DataAnnotations;

namespace HospitalMS.Common.Auth;

/// <summary>Locks an account for a while after repeated failed sign-ins (section "LoginLockout").</summary>
public sealed class LoginLockoutSettings
{
    public const string SectionName = "LoginLockout";

    /// <summary>Failed attempts in a row before the account is locked.</summary>
    [Range(1, 100)]
    public int MaxFailedAttempts { get; init; } = 5;

    /// <summary>How long a locked account refuses sign-in.</summary>
    [Range(1, 1440)]
    public int LockoutMinutes { get; init; } = 15;
}
