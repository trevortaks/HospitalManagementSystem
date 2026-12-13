using HospitalMS.Business.Models;
using HospitalMS.Business.Repositories;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Constants;
using HospitalMS.Data.Persistence;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace HospitalMS.Business.Services;

public sealed class UserService(
    IRepository<User> repository,
    HospitalDbContext dbContext,
    IPasswordHasher passwordHasher,
    IJwtTokenProvider jwtTokenProvider,
    IOptions<JwtSettings> jwtOptions,
    IOptions<LoginLockoutSettings>? lockoutOptions = null) : IUserService
{
    private readonly JwtSettings _jwtSettings = jwtOptions.Value;
    private readonly LoginLockoutSettings _lockout = lockoutOptions?.Value ?? new LoginLockoutSettings();

    // Verified against when the username doesn't exist, so an unknown user takes as long to
    // refuse as a wrong password and response times don't reveal which usernames exist.
    private static string? _dummyHash;

    private enum LoginOutcome { Success, WrongPassword, Locked }

    public async Task<AuthResponse> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken = default)
    {
        if (!UserRoles.IsValid(request.Role))
            throw new ArgumentException($"'{request.Role}' is not a valid role.", nameof(request));

        if (string.IsNullOrWhiteSpace(request.Username))
            throw new ArgumentException("Username is required.");

        if (string.IsNullOrWhiteSpace(request.Email))
            throw new ArgumentException("Email is required.");

        if (!PasswordPolicy.IsSatisfiedBy(request.Password))
            throw new ArgumentException(PasswordPolicy.Description);

        // Store the canonical spelling: role checks ("Admin") are case-sensitive.
        var role = UserRoles.All.First(r => string.Equals(r, request.Role, StringComparison.OrdinalIgnoreCase));

        var existing = await dbContext.Users
            .AsNoTracking()
            .SingleOrDefaultAsync(u => u.Username == request.Username, cancellationToken);

        if (existing is not null)
            throw new InvalidOperationException($"Username '{request.Username}' is already taken.");

        var user = new User
        {
            Username = request.Username,
            Email = request.Email,
            Role = role,
            PasswordHash = passwordHasher.HashPassword(request.Password),
            IsActive = true
        };

        await repository.AddAsync(user, cancellationToken);
        return BuildAuthResponse(user);
    }

    public async Task<bool> EnsureAdminExistsAsync(string username, string email, string password, CancellationToken cancellationToken = default)
    {
        if (await dbContext.Users.AnyAsync(u => u.Role == UserRoles.Admin, cancellationToken))
            return false;

        await RegisterAsync(new RegisterRequest(username, email, password, UserRoles.Admin), cancellationToken);
        return true;
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default)
    {
        var password = request.Password ?? string.Empty;
        User? signedIn = null;
        DateTime? lockedUntil = null;

        // Failed attempts are counted on the user row; parallel attempts on the same account
        // conflict on its concurrency token and are retried, so none of them goes uncounted.
        var outcome = await dbContext.SaveWithRetryAsync(async ct =>
        {
            var user = await dbContext.Users
                .SingleOrDefaultAsync(u => u.Username == request.Username && u.IsActive, ct);
            if (user is null)
            {
                VerifyOrFalse(password, _dummyHash ??= passwordHasher.HashPassword("not-a-real-password-1"));
                return (LoginOutcome?)null;
            }

            var now = DateTime.UtcNow;
            if (user.LockoutEndUtc > now)
            {
                // Don't even check the password while locked: guesses during a lockout are wasted.
                lockedUntil = user.LockoutEndUtc;
                return LoginOutcome.Locked;
            }

            if (!VerifyOrFalse(password, user.PasswordHash))
            {
                user.FailedLoginCount++;
                if (user.FailedLoginCount >= _lockout.MaxFailedAttempts)
                {
                    user.FailedLoginCount = 0;
                    user.LockoutEndUtc = now.AddMinutes(_lockout.LockoutMinutes);
                    lockedUntil = user.LockoutEndUtc;
                }

                await dbContext.SaveChangesAsync(ct);
                return lockedUntil is null ? LoginOutcome.WrongPassword : LoginOutcome.Locked;
            }

            if (user.FailedLoginCount != 0 || user.LockoutEndUtc is not null)
            {
                user.FailedLoginCount = 0;
                user.LockoutEndUtc = null;
                await dbContext.SaveChangesAsync(ct);
            }

            signedIn = user;
            return LoginOutcome.Success;
        }, cancellationToken);

        return outcome switch
        {
            LoginOutcome.Success => BuildAuthResponse(signedIn!),
            LoginOutcome.Locked => throw new AccountLockedException(lockedUntil!.Value),
            _ => throw new UnauthorizedAccessException("Invalid username or password.")
        };
    }

    /// <summary>Clears a lockout and the failed-attempt count (Admin action).</summary>
    public async Task<UserSummary> UnlockAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var user = await dbContext.Users.FindAsync([id], cancellationToken)
            ?? throw new KeyNotFoundException($"User {id} not found.");
        user.FailedLoginCount = 0;
        user.LockoutEndUtc = null;
        await dbContext.SaveChangesAsync(cancellationToken);
        return ToSummary(user);
    }

    private bool VerifyOrFalse(string password, string hash) =>
        !string.IsNullOrEmpty(password) && !string.IsNullOrEmpty(hash) && passwordHasher.VerifyPassword(password, hash);

    public async Task<IReadOnlyList<UserSummary>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var users = await dbContext.Users
            .AsNoTracking()
            .OrderByDescending(u => u.CreatedAtUtc)
            .ToListAsync(cancellationToken);

        return users.Select(ToSummary).ToArray();
    }

    public async Task<UserSummary?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var user = await dbContext.Users
            .AsNoTracking()
            .SingleOrDefaultAsync(u => u.Id == id, cancellationToken);
        return user is null ? null : ToSummary(user);
    }

    public async Task<UserSummary> UpdateProfileAsync(Guid id, UpdateUserProfileRequest request, CancellationToken cancellationToken = default)
    {
        var user = await dbContext.Users.FindAsync([id], cancellationToken)
            ?? throw new KeyNotFoundException($"User {id} not found.");

        user.FirstName = request.FirstName;
        user.LastName = request.LastName;
        user.PhoneNumber = request.PhoneNumber;
        user.AddressLine1 = request.AddressLine1;
        user.City = request.City;
        user.PostalCode = request.PostalCode;
        user.Country = request.Country;
        user.Specialization = request.Specialization;
        user.LicenseNumber = request.LicenseNumber;
        user.Bio = request.Bio;

        await dbContext.SaveChangesAsync(cancellationToken);
        return ToSummary(user);
    }

    public async Task<UserSummary> ToggleActiveAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var user = await dbContext.Users.FindAsync([id], cancellationToken)
            ?? throw new KeyNotFoundException($"User {id} not found.");
        user.IsActive = !user.IsActive;
        await dbContext.SaveChangesAsync(cancellationToken);
        return ToSummary(user);
    }

    private static UserSummary ToSummary(User u) => new(
        u.Id, u.Username, u.Email, u.Role, u.IsActive, u.CreatedAtUtc,
        u.FirstName, u.LastName, u.PhoneNumber,
        u.AddressLine1, u.City, u.PostalCode, u.Country,
        u.Specialization, u.LicenseNumber, u.Bio,
        u.LockoutEndUtc > DateTime.UtcNow ? u.LockoutEndUtc : null);

    private AuthResponse BuildAuthResponse(User user)
    {
        var token = jwtTokenProvider.GenerateToken(
            userId: user.Id.ToString(),
            userName: user.Username,
            roles: [user.Role]);

        return new AuthResponse(
            Token: token,
            Username: user.Username,
            Role: user.Role,
            ExpiresAt: DateTime.UtcNow.AddMinutes(_jwtSettings.ExpiryMinutes),
            UserId: user.Id);
    }
}
