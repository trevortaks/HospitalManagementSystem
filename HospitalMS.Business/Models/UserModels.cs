using System.ComponentModel.DataAnnotations;

namespace HospitalMS.Business.Models;

public sealed record UserSummary(
    Guid Id,
    string Username,
    string Email,
    string Role,
    bool IsActive,
    DateTime CreatedAtUtc,
    string? FirstName = null,
    string? LastName = null,
    string? PhoneNumber = null,
    string? AddressLine1 = null,
    string? City = null,
    string? PostalCode = null,
    string? Country = null,
    string? Specialization = null,
    string? LicenseNumber = null,
    string? Bio = null);

/// <summary>What any signed-in user may see about a staff member.</summary>
public sealed record StaffMember(Guid Id, string Name, string Role);

/// <summary>How many accounts of a role can sign in, and how many cannot.</summary>
public sealed record RoleCount(string Role, int Active, int Inactive);

public sealed record UpdateUserProfileRequest(
    [StringLength(100)] string? FirstName = null,
    [StringLength(100)] string? LastName = null,
    [StringLength(20)] string? PhoneNumber = null,
    [StringLength(200)] string? AddressLine1 = null,
    [StringLength(100)] string? City = null,
    [StringLength(20)] string? PostalCode = null,
    [StringLength(100)] string? Country = null,
    [StringLength(200)] string? Specialization = null,
    [StringLength(100)] string? LicenseNumber = null,
    [StringLength(1000)] string? Bio = null);

/// <summary>Which accounts an Admin looks for.</summary>
public sealed record AccountQuery(string? Text = null, string? Role = null, bool? Active = null, int Page = 1, int PageSize = 25);

/// <summary>Whether a patient's sign-in shows a record.</summary>
public static class RecordLink
{
    public const string Linked = "Linked";
    public const string Requested = "Requested";
    public const string None = "None";
}

/// <param name="RecordLink">For patients only; see <see cref="Models.RecordLink"/>.</param>
public sealed record AccountRow(
    Guid Id, string Username, string Name, string Email, string Role, bool IsActive, DateTime CreatedAtUtc,
    DateTime? EmailVerifiedAtUtc, bool HasSecondFactor, string? RecordLink);

public sealed record AccountDetails(
    AccountRow Account, UserSummary Profile, Guid? PatientId, string? PatientNumber, DateTime? LastSignInAtUtc,
    int RecoveryCodesLeft, bool EmailReady);

public sealed record SetActiveRequest(bool Active);

public sealed record ChangeEmailRequest(string Email);

public sealed record AdminResetRequest(bool SendEmail);

/// <summary><paramref name="Token"/> is there only when the Admin chose to hand the link over; it is not kept anywhere.</summary>
public sealed record AdminResetResponse(string? Token, DateTime ExpiresAtUtc);
