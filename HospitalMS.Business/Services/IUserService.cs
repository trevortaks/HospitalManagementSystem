using HospitalMS.Business.Models;

namespace HospitalMS.Business.Services;

public interface IUserService
{
    /// <summary>
    /// Creates an account with any role. This does not check who is asking: callers must allow
    /// only Admins to create staff accounts, and anonymous sign-up only for <c>Patient</c>.
    /// </summary>
    Task<AuthResponse> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates an Admin account with these credentials if no Admin exists yet.
    /// Returns true if it created one.
    /// </summary>
    Task<bool> EnsureAdminExistsAsync(string username, string email, string password, CancellationToken cancellationToken = default);
    Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<UserSummary>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<UserSummary?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<UserSummary> UpdateProfileAsync(Guid id, UpdateUserProfileRequest request, CancellationToken cancellationToken = default);
    Task<UserSummary> UnlockAsync(Guid id, CancellationToken cancellationToken = default);
    Task<UserSummary> ToggleActiveAsync(Guid id, CancellationToken cancellationToken = default);
}
