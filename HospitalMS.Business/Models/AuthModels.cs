namespace HospitalMS.Business.Models;

public sealed record RegisterRequest(
    string Username,
    string Email,
    string Password,
    string Role,
    string? MedicalRecordNumber = null);

/// <summary>First-run setup. The role is not a choice, and the token proves the visitor runs the server.</summary>
public sealed record SetupAdminRequest(
    string Username,
    string Email,
    string Password,
    string? SetupToken = null);

/// <summary>Public sign-up. It has no role on purpose: the account is always a Patient.</summary>
public sealed record PatientSignUpRequest(
    string Username,
    string Email,
    string Password);

public sealed record LoginRequest(
    string Username,
    string Password);

public sealed record AuthResponse(
    string Token,
    string Username,
    string Role,
    DateTime ExpiresAt,
    Guid UserId = default);
