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
    [FromKeyedServices(SignInRateLimiter.SignUpKey)] SignInRateLimiter signUpLimiter) : AppController(httpClientFactory)
{
    private const string TokenSessionKey = "jwt_token";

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

        await StartSessionAsync(response, cancellationToken);
        return RedirectToAction("Index", "Dashboard");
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

        await StartSessionAsync(response, cancellationToken);
        TempData["SuccessMessage"] = "Welcome! Your account is ready.";
        return RedirectToAction("Index", "Portal");
    }

    private async Task StartSessionAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        var auth = await response.Content.ReadFromJsonAsync<AuthResponse>(cancellationToken: cancellationToken);
        HttpContext.Session.Clear(); // nothing of a previous user may remain
        HttpContext.Session.SetString(TokenSessionKey, auth!.Token);
        HttpContext.Session.SetString("username", auth.Username);
        HttpContext.Session.SetString("role", auth.Role);
        HttpContext.Session.SetString("userId", auth.UserId.ToString());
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
            return RedirectToAction("Index", "Dashboard");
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
