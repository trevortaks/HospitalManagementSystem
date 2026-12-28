using System.Net;
using HospitalMS.Business.Models;
using HospitalMS.Common.Constants;
using HospitalMS.Common.RateLimiting;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.Web.Controllers;

[Route("auth")]
public sealed class AuthController(
    IHttpClientFactory httpClientFactory,
    SignInRateLimiter signInLimiter,
    [FromKeyedServices(SignInRateLimiter.SignUpKey)] SignInRateLimiter signUpLimiter,
    [FromKeyedServices(SignInRateLimiter.RecoveryKey)] SignInRateLimiter recoveryLimiter) : AppController(httpClientFactory)
{
    private const string SecondFactorKey = "second_factor";

    [HttpGet("login")]
    public IActionResult Login() => View(new LoginRequest(string.Empty, string.Empty));

    [HttpPost("login")]
    public async Task<IActionResult> Login(LoginRequest request, CancellationToken cancellationToken)
    {
        if (!signInLimiter.TryAcquireForAddress(HttpContext.Connection.RemoteIpAddress))
        {
            return TooManySignInAttempts(request);
        }

        var client = Api();
        var response = await client.PostAsJsonAsync("/api/auth/login", request, cancellationToken);

        if (response.StatusCode == HttpStatusCode.TooManyRequests)
        {
            return TooManySignInAttempts(request);
        }

        if (!response.IsSuccessStatusCode)
        {
            ModelState.AddModelError(string.Empty, "Invalid username or password.");
            return View(request);
        }

        var auth = (await response.Content.ReadFromJsonAsync<AuthResponse>(cancellationToken))!;
        if (auth.SecondFactorToken is { } step)
        {
            HttpContext.Session.Clear();
            HttpContext.Session.SetString(SecondFactorKey, step);
            return RedirectToAction(nameof(Code));
        }

        StartSession(auth);
        return RedirectToAction("Index", "Dashboard");
    }

    /// <summary>The second step, for accounts with an authenticator app.</summary>
    [HttpGet("code")]
    public IActionResult Code() => HttpContext.Session.GetString(SecondFactorKey) is null ? RedirectToAction(nameof(Login)) : View();

    [HttpPost("code")]
    public async Task<IActionResult> Code(string? code, CancellationToken cancellationToken)
    {
        if (HttpContext.Session.GetString(SecondFactorKey) is not { } step) return RedirectToAction(nameof(Login));
        using var response = signInLimiter.TryAcquireForAddress(HttpContext.Connection.RemoteIpAddress)
            ? await Api().PostAsJsonAsync("/api/auth/second-factor", new SecondFactorRequest(step, code ?? ""), cancellationToken)
            : new HttpResponseMessage(HttpStatusCode.TooManyRequests);
        if (response.IsSuccessStatusCode)
        {
            StartSession((await response.Content.ReadFromJsonAsync<AuthResponse>(cancellationToken))!);
            return RedirectToAction("Index", "Dashboard");
        }

        var message = await ApiErrorAsync(response, "Too many tries. Try again in a minute.", cancellationToken);
        if (response.StatusCode == HttpStatusCode.Unauthorized)
        {
            HttpContext.Session.Clear();
            TempData["Error"] = message;
            return RedirectToAction(nameof(Login));
        }
        if (response.StatusCode == HttpStatusCode.TooManyRequests) Response.StatusCode = StatusCodes.Status429TooManyRequests;
        ModelState.AddModelError(string.Empty, message);
        return View();
    }

    [HttpGet("forgot-password")]
    public async Task<IActionResult> ForgotPassword(CancellationToken cancellationToken) =>
        View((await Api().GetFromJsonAsync<SignInOptions>("/api/auth/options", cancellationToken))!);

    [HttpPost("forgot-password")]
    public async Task<IActionResult> ForgotPassword(string? account, CancellationToken cancellationToken)
    {
        if (await RecoverAsync("/api/auth/forgot-password", new ForgotPasswordRequest(account?.Trim() ?? ""), cancellationToken) is { } problem)
        {
            ModelState.AddModelError(string.Empty, problem);
            return View(new SignInOptions(true));
        }
        ViewData["Sent"] = true; // whether or not there is such an account
        return View(new SignInOptions(true));
    }

    [HttpGet("reset-password")]
    public IActionResult ResetPassword() => View(new ResetPasswordRequest("", ""));

    [HttpPost("reset-password")]
    public async Task<IActionResult> ResetPassword(ResetPasswordRequest request, string? repeat, CancellationToken cancellationToken)
    {
        if (ModelState.IsValid && request.Password != repeat) ModelState.AddModelError(string.Empty, "The two passwords are not the same.");
        if (!ModelState.IsValid) return View(request with { Password = "" });
        if (await RecoverAsync("/api/auth/reset-password", request with { Token = request.Token.Trim() }, cancellationToken) is { } problem)
        {
            ModelState.AddModelError(string.Empty, problem);
            return View(request with { Password = "" });
        }
        HttpContext.Session.Clear();
        TempData["Done"] = "Your new password is saved. You can log in with it now.";
        return RedirectToAction(nameof(Login));
    }

    [HttpGet("verify-email")]
    public IActionResult VerifyEmail() => View(new VerifyEmailRequest(""));

    /// <summary>Only the button confirms: programs that check links in emails open them too.</summary>
    [HttpPost("verify-email")]
    public async Task<IActionResult> VerifyEmail(VerifyEmailRequest request, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid) return View(request);
        if (await RecoverAsync("/api/auth/verify-email", new VerifyEmailRequest(request.Token.Trim()), cancellationToken) is { } problem)
        {
            ModelState.AddModelError(string.Empty, problem);
            return View(request);
        }
        ViewData["Verified"] = true;
        return View(request);
    }

    /// <summary>Null when the API accepted it, or what to tell the visitor.</summary>
    private async Task<string?> RecoverAsync<T>(string url, T request, CancellationToken cancellationToken)
    {
        using var response = recoveryLimiter.TryAcquireForAddress(HttpContext.Connection.RemoteIpAddress)
            ? await Api().PostAsJsonAsync(url, request, cancellationToken)
            : new HttpResponseMessage(HttpStatusCode.TooManyRequests);
        if (response.IsSuccessStatusCode) return null;
        if (response.StatusCode != HttpStatusCode.TooManyRequests) return await ApiErrorAsync(response, "This did not work. Please try again.", cancellationToken);
        Response.StatusCode = StatusCodes.Status429TooManyRequests;
        return "Too many tries. Try again in a minute.";
    }

    [HttpGet("sign-up")]
    public IActionResult SignUp() => View(new PatientSignUpRequest(string.Empty, string.Empty, string.Empty));

    [HttpPost("sign-up")]
    public async Task<IActionResult> SignUp(PatientSignUpRequest request, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid) return View(request);

        var response = signUpLimiter.TryAcquireForAddress(HttpContext.Connection.RemoteIpAddress)
            ? await Api().PostAsJsonAsync("/api/auth/sign-up", request, cancellationToken)
            : new HttpResponseMessage(HttpStatusCode.TooManyRequests);

        if (response.StatusCode == HttpStatusCode.TooManyRequests)
        {
            Response.StatusCode = StatusCodes.Status429TooManyRequests;
            ModelState.AddModelError(string.Empty, "Too many new accounts. Try again in a minute.");
            return View(request);
        }

        if (!response.IsSuccessStatusCode)
        {
            ModelState.AddModelError(string.Empty,
                await ApiErrorAsync(response, "The account could not be created. Please try again.", cancellationToken));
            return View(request);
        }

        StartSession((await response.Content.ReadFromJsonAsync<AuthResponse>(cancellationToken))!);
        TempData["SuccessMessage"] = "Welcome! Your account is ready.";
        return RedirectToAction("Index", "Portal");
    }

    // Used twice: by an Admin to add accounts, and once by the first visitor to create
    // the first Admin. The API enforces both rules; this only picks the right form.
    private bool IsAdmin => HttpContext.Session.GetString("role") == UserRoles.Admin;

    [HttpGet("register")]
    public async Task<IActionResult> Register(CancellationToken cancellationToken)
    {
        if (!IsAdmin && !await Api().GetFromJsonAsync<bool>("/api/auth/setup-required", cancellationToken))
            return RedirectToAction("Login");

        ViewData["IsSetup"] = !IsAdmin;
        return View(new RegisterRequest(string.Empty, string.Empty, string.Empty, IsAdmin ? string.Empty : UserRoles.Admin));
    }

    [HttpPost("register")]
    public async Task<IActionResult> Register(RegisterRequest request, string? setupToken, CancellationToken cancellationToken)
    {
        var isAdmin = IsAdmin;
        var response = isAdmin
            ? await Api().PostAsJsonAsync("/api/users", request, cancellationToken)
            : await Api().PostAsJsonAsync("/api/auth/register",
                new SetupAdminRequest(request.Username, request.Email, request.Password, setupToken), cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            ViewData["IsSetup"] = !isAdmin;
            ModelState.AddModelError(string.Empty,
                await ApiErrorAsync(response, "The account could not be created. The username may already be taken.", cancellationToken));
            return View(request);
        }

        if (isAdmin)
        {
            TempData["SuccessMessage"] = $"{request.Role} account '{request.Username}' created.";
            var created = (await response.Content.ReadFromJsonAsync<UserSummary>(cancellationToken))!;
            return RedirectToAction("Details", "Users", new { created.Id });
        }

        return RedirectToAction("Login");
    }

    [HttpPost("logout")]
    public IActionResult Logout()
    {
        HttpContext.Session.Clear();
        return RedirectToAction("Login");
    }

    private ViewResult TooManySignInAttempts(LoginRequest request)
    {
        Response.StatusCode = StatusCodes.Status429TooManyRequests;
        ModelState.AddModelError(string.Empty, "Too many sign-in attempts. Try again in a minute.");
        return View("Login", request);
    }
}
