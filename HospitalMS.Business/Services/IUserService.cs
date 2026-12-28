using HospitalMS.Business.Models;

namespace HospitalMS.Business.Services;

public interface IUserService
{
    Task<AuthResponse> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken = default);
    /// <summary>True until the first Admin account exists.</summary>
    Task<bool> IsSetupRequiredAsync(CancellationToken cancellationToken = default);
    /// <summary>Creates the first Admin account; throws <see cref="UnauthorizedAccessException"/> once one exists.</summary>
    Task<AuthResponse> RegisterFirstAdminAsync(RegisterRequest request, CancellationToken cancellationToken = default);
    /// <summary>Public sign-up: always a Patient account, and not linked to any patient record.</summary>
    Task<AuthResponse> SignUpPatientAsync(PatientSignUpRequest request, CancellationToken cancellationToken = default);
    /// <summary>Whether a sign-in token for this user and role should still be accepted.</summary>
    Task<bool> IsActiveInRoleAsync(Guid userId, string role, CancellationToken cancellationToken = default);
    Task<UserSummary> CreateUserAsync(RegisterRequest request, CancellationToken cancellationToken = default);
    Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<UserSummary>> GetAllAsync(CancellationToken cancellationToken = default);
    /// <summary>Active, non-patient accounts by display name.</summary>
    Task<IReadOnlyList<StaffMember>> GetStaffAsync(CancellationToken cancellationToken = default);
    Task<UserSummary?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<UserSummary> UpdateProfileAsync(Guid id, UpdateUserProfileRequest request, CancellationToken cancellationToken = default);
    /// <summary>Throws <see cref="InvalidOperationException"/> rather than deactivate the last active Admin.</summary>
    Task<UserSummary> ToggleActiveAsync(Guid id, CancellationToken cancellationToken = default);
}
