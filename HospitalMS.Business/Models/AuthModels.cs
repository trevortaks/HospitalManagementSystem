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

/// <summary>With a <paramref name="SecondFactorToken"/> there is no <paramref name="Token"/> yet: a code has to follow.</summary>
public sealed record AuthResponse(
    string Token,
    string Username,
    string Role,
    DateTime ExpiresAt,
    Guid UserId = default,
    string? SecondFactorToken = null);

/// <summary>The second step of signing in: what the first step gave, and a code of the authenticator app or a recovery code.</summary>
public sealed record SecondFactorRequest(string Token, string Code);

/// <param name="PasswordByEmail">Whether forgotten passwords can be replaced by email.</param>
public sealed record SignInOptions(bool PasswordByEmail);

/// <summary>Someone forgot a password. The answer never tells whether there is such an account.</summary>
public sealed record ForgotPasswordRequest(string Account);

public sealed record ResetPasswordRequest(string Token, string Password);

public sealed record VerifyEmailRequest(string Token);

public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword);

/// <summary>What people see about their own account.</summary>
public sealed record MyAccount(
    string Username, string Email, string Role, DateTime? EmailVerifiedAtUtc, bool CanVerifyEmail, bool MustVerifyEmail,
    bool SecondFactorOffered, DateTime? SecondFactorSinceUtc, int RecoveryCodesLeft);

public sealed record StartSecondFactorRequest(string Password);

/// <summary>To be shown once, while the app is being set up.</summary>
public sealed record SecondFactorSetup(string Secret, string Uri);

public sealed record ConfirmSecondFactorRequest(string Code);

/// <summary>Changing the protection of an account needs both things that protect it.</summary>
public sealed record ProveSecondFactorRequest(string Password, string Code);

/// <summary><paramref name="Session"/> replaces the present sign-in, because all others end.</summary>
public sealed record SecondFactorEnabled(IReadOnlyList<string> RecoveryCodes, AuthResponse Session);
