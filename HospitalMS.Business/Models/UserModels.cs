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

public sealed record UpdateUserProfileRequest(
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
