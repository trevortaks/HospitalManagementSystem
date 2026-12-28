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
    IOptions<JwtSettings> jwtOptions) : IUserService
{
    private readonly JwtSettings _jwtSettings = jwtOptions.Value;
    private static string? _nobodysHash;

    public async Task<AuthResponse> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken = default)
    {
        var user = await CreateUserInternalAsync(request, cancellationToken);
        return BuildAuthResponse(user);
    }

    public async Task<UserSummary> CreateUserAsync(RegisterRequest request, CancellationToken cancellationToken = default)
    {
        var user = await CreateUserInternalAsync(request, cancellationToken);
        return ToSummary(user);
    }

    private async Task<User> CreateUserInternalAsync(RegisterRequest request, CancellationToken cancellationToken)
    {
        if (!UserRoles.IsValid(request.Role))
            throw new ArgumentException($"'{request.Role}' is not a valid role.", nameof(request));

        var username = await CheckNewAccountAsync(request.Username, request.Email, request.Password, cancellationToken);

        // A patient login shows one patient's records, so it must name that patient.
        Guid? linkedPatientId = null;
        if (string.Equals(request.Role, UserRoles.Patient, StringComparison.OrdinalIgnoreCase))
        {
            var mrn = request.MedicalRecordNumber?.Trim();
            linkedPatientId = await dbContext.Patients
                .Where(p => p.MedicalRecordNumber == mrn)
                .Select(p => (Guid?)p.Id)
                .SingleOrDefaultAsync(cancellationToken)
                ?? throw new ArgumentException("Enter the medical record number of an existing patient.");

            if (await dbContext.Users.AnyAsync(u => u.LinkedPatientId == linkedPatientId, cancellationToken))
                throw new InvalidOperationException("That patient already has an account.");
        }

        // Keep one spelling: every role check in the application compares exactly.
        var role = UserRoles.All.First(r => string.Equals(r, request.Role, StringComparison.OrdinalIgnoreCase));
        return await CreateAsync(username, request.Email, request.Password, role, linkedPatientId, cancellationToken);
    }

    public async Task<AuthResponse> SignUpPatientAsync(PatientSignUpRequest request, CancellationToken cancellationToken = default)
    {
        var username = await CheckNewAccountAsync(request.Username, request.Email, request.Password, cancellationToken);
        return BuildAuthResponse(await CreateAsync(username, request.Email, request.Password, UserRoles.Patient, null, cancellationToken));
    }

    /// <summary>Applies the account rules and returns the username to store.</summary>
    private async Task<string> CheckNewAccountAsync(string? username, string? email, string? password, CancellationToken cancellationToken)
    {
        username = username?.Trim();
        AccountRules.Check(username, email?.Trim(), password);

        // "Admin" next to "admin" would let one person pass for another.
        var lowered = username!.ToLower();
        if (await dbContext.Users.AnyAsync(u => u.Username.ToLower() == lowered, cancellationToken))
            throw new InvalidOperationException($"Username '{username}' is already taken.");

        return username;
    }

    private async Task<User> CreateAsync(
        string username, string email, string password, string role, Guid? linkedPatientId, CancellationToken cancellationToken)
    {
        var user = new User
        {
            Username = username,
            Email = email.Trim(),
            Role = role,
            LinkedPatientId = linkedPatientId,
            PasswordHash = passwordHasher.HashPassword(password),
            IsActive = true
        };

        await repository.AddAsync(user, cancellationToken);
        return user;
    }

    public Task<bool> IsCurrentAsync(Guid userId, string role, Guid? sessionStamp, CancellationToken cancellationToken = default) =>
        dbContext.Users.AnyAsync(u => u.Id == userId && u.IsActive && u.Role == role && u.SessionStamp == sessionStamp, cancellationToken);

    public async Task<bool> IsSetupRequiredAsync(CancellationToken cancellationToken = default) =>
        !await dbContext.Users.AnyAsync(u => u.Role == UserRoles.Admin, cancellationToken);

    public async Task<AuthResponse> RegisterFirstAdminAsync(RegisterRequest request, CancellationToken cancellationToken = default)
    {
        if (!await IsSetupRequiredAsync(cancellationToken))
            throw new UnauthorizedAccessException("Accounts can only be created by an administrator.");

        return await RegisterAsync(request with { Role = UserRoles.Admin }, cancellationToken);
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default)
    {
        var user = await dbContext.Users
            .AsNoTracking()
            .SingleOrDefaultAsync(u => u.Username == request.Username && u.IsActive, cancellationToken);

        // Always the same work: a quick refusal would tell that there is no such account.
        var known = !string.IsNullOrWhiteSpace(request.Password)
            && passwordHasher.VerifyPassword(request.Password, user?.PasswordHash ?? (_nobodysHash ??= passwordHasher.HashPassword(OneTimeSecret.Create())));
        if (user is null || !known) throw new UnauthorizedAccessException("Invalid username or password.");

        if (await dbContext.UserAuthenticators.AnyAsync(a => a.UserId == user.Id && a.EnabledAtUtc != null, cancellationToken))
        {
            var (row, secret) = dbContext.AddAccountToken(user.Id, AccountTokenPurpose.SecondFactor, SecondFactorService.SignInTime);
            await dbContext.SaveChangesAsync(cancellationToken);
            return new AuthResponse("", "", "", row.ExpiresAtUtc!.Value, SecondFactorToken: secret);
        }

        dbContext.AddAccountEvent(user, AuditAction.LoggedIn);
        await dbContext.SaveChangesAsync(cancellationToken);
        return BuildAuthResponse(user);
    }

    public async Task<IReadOnlyList<UserSummary>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var users = await dbContext.Users
            .AsNoTracking()
            .OrderByDescending(u => u.CreatedAtUtc)
            .ToListAsync(cancellationToken);

        return users.Select(ToSummary).ToArray();
    }

    public async Task<PagedResult<UserSummary>> GetPageAsync(ListQuery list, string? role = null, CancellationToken cancellationToken = default)
    {
        var query = dbContext.Users.AsNoTracking();
        if (!string.IsNullOrEmpty(role)) query = query.Where(u => u.Role == role);
        if (list.Status is ActiveState.Active or ActiveState.Inactive) query = query.Where(u => u.IsActive == (list.Status == ActiveState.Active));
        foreach (var word in Paging.Words(list.Text))
            query = query.Where(u => u.Username.ToLower().Contains(word) || u.Email.ToLower().Contains(word)
                || (u.FirstName != null && u.FirstName.ToLower().Contains(word)) || (u.LastName != null && u.LastName.ToLower().Contains(word))
                || (u.PhoneNumber != null && u.PhoneNumber.Contains(word)) || (u.Specialization != null && u.Specialization.ToLower().Contains(word)));

        var sorted = list.Sort switch
        {
            "email" => query.By(u => u.Email, list.Desc),
            "specialization" => query.By(u => u.Specialization, list.Desc),
            "status" => query.By(u => !u.IsActive, list.Desc),
            "created" => query.By(u => u.CreatedAtUtc, list.Desc),
            _ => query.By(u => u.Username, list.Desc)
        };
        return await sorted.ToPageAsync(list.Page, list.PageSize, ToSummary, cancellationToken);
    }

    public async Task<IReadOnlyList<RoleCount>> CountByRoleAsync(CancellationToken cancellationToken = default) =>
        [.. (await dbContext.Users.GroupBy(u => u.Role).Select(g => new { Role = g.Key, All = g.Count(), Active = g.Count(u => u.IsActive) }).ToListAsync(cancellationToken))
            .Select(r => new RoleCount(r.Role, r.Active, r.All - r.Active)).OrderBy(r => r.Role)];

    public async Task<StaffMember?> GetStaffMemberAsync(Guid id, CancellationToken cancellationToken = default) =>
        await dbContext.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == id && u.Role != UserRoles.Patient, cancellationToken) is { } user
            ? new StaffMember(user.Id, PersonName.Of(user), user.Role) : null;

    public async Task<IReadOnlyList<StaffMember>> GetStaffAsync(IReadOnlyCollection<string>? roles = null, CancellationToken cancellationToken = default)
    {
        var staff = dbContext.Users.AsNoTracking().Where(u => u.IsActive && u.Role != UserRoles.Patient);
        if (roles is { Count: > 0 }) staff = staff.Where(u => roles.Contains(u.Role));
        var users = await staff
            .Select(u => new { u.Id, u.FirstName, u.LastName, u.Username, u.Role })
            .ToListAsync(cancellationToken);

        return users
            .Select(u =>
            {
                var fullName = $"{u.FirstName} {u.LastName}".Trim();
                return new StaffMember(u.Id, fullName.Length > 0 ? fullName : u.Username, u.Role);
            })
            .OrderBy(s => s.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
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

    public Task<UserSummary> ToggleActiveAsync(Guid id, CancellationToken cancellationToken = default) => SetActiveAsync(id, null, cancellationToken);

    public async Task<UserSummary> SetActiveAsync(Guid id, bool? active, CancellationToken cancellationToken = default)
    {
        await using var transaction = await dbContext.BeginLockedAsync([AccountParts.AdminsLock, AccountParts.Lock(id)], cancellationToken);
        var user = await dbContext.Users.FindAsync([id], cancellationToken)
            ?? throw new KeyNotFoundException($"User {id} not found.");
        var wanted = active ?? !user.IsActive;
        if (wanted == user.IsActive) return ToSummary(user);

        // Setup only runs while no Admin account exists at all, so this could not be undone from the site.
        if (!wanted && user.Role == UserRoles.Admin
            && !await dbContext.Users.AnyAsync(u => u.Id != id && u.IsActive && u.Role == UserRoles.Admin, cancellationToken))
            throw new InvalidOperationException("This is the only active administrator, so it cannot be deactivated.");

        user.IsActive = wanted;
        // Otherwise a sign-in from before would work again after a quick reactivation, and so would an old link.
        if (!wanted)
        {
            await dbContext.EndSessionsAsync(user, cancellationToken);
            await dbContext.UseUpAsync(id, AccountTokenPurpose.PasswordReset, cancellationToken);
        }
        await dbContext.SaveChangesAsync(cancellationToken);
        if (transaction is not null) await transaction.CommitAsync(cancellationToken);
        return ToSummary(user);
    }

    internal static UserSummary ToSummary(User u) => new(
        u.Id, u.Username, u.Email, u.Role, u.IsActive, u.CreatedAtUtc,
        u.FirstName, u.LastName, u.PhoneNumber,
        u.AddressLine1, u.City, u.PostalCode, u.Country,
        u.Specialization, u.LicenseNumber, u.Bio);

    private AuthResponse BuildAuthResponse(User user) => jwtTokenProvider.SignedIn(_jwtSettings, user);
}
