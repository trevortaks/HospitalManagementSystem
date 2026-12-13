using System.Security.Claims;
using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using HospitalMS.Common.Constants;
using HospitalMS.Web.Filters;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.Web.Controllers;

[Route("auth")]
public sealed class AuthController(IUserService userService) : Controller
{
    [HttpGet("login")]
    public IActionResult Login() => View(new LoginRequest(string.Empty, string.Empty));

    [HttpPost("login")]
    public async Task<IActionResult> Login(LoginRequest request, string? returnUrl, CancellationToken cancellationToken)
    {
        AuthResponse auth;
        try
        {
            auth = await userService.LoginAsync(request, cancellationToken);
        }
        catch (UnauthorizedAccessException)
        {
            ModelState.AddModelError(string.Empty, "Invalid username or password.");
            return View(request);
        }

        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            CreatePrincipal(auth),
            new AuthenticationProperties { IsPersistent = false });

        HttpContext.Session.SetString(SessionKeys.Username, auth.Username);
        HttpContext.Session.SetString(SessionKeys.Role, auth.Role);
        HttpContext.Session.SetString(SessionKeys.UserId, auth.UserId.ToString());

        return Url.IsLocalUrl(returnUrl) ? Redirect(returnUrl) : RedirectToAction("Index", "Dashboard");
    }

    [HttpGet("register")]
    public IActionResult Register() => View(new RegisterRequest(string.Empty, string.Empty, string.Empty, string.Empty));

    [HttpPost("register")]
    public async Task<IActionResult> Register(RegisterRequest request, CancellationToken cancellationToken)
    {
        try
        {
            await userService.RegisterAsync(request, cancellationToken);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            ModelState.AddModelError(string.Empty, "Registration failed. Username may already be taken.");
            return View(request);
        }

        return RedirectToAction("Login");
    }

    [HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        HttpContext.Session.Clear();
        return RedirectToAction("Login");
    }

    /// <summary>
    /// The cookie carries the same identity, role and permission claims as the API's JWT,
    /// so pages and API endpoints are authorized by the same rules.
    /// </summary>
    private static ClaimsPrincipal CreatePrincipal(AuthResponse auth)
    {
        var userId = auth.UserId.ToString();
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, userId),
            new("sub", userId),
            new(ClaimTypes.Name, auth.Username),
            new(ClaimTypes.Role, auth.Role)
        };
        claims.AddRange(Permissions.GetPermissionsForRoles([auth.Role])
            .Select(permission => new Claim(Permissions.PermissionClaimType, permission)));

        var identity = new ClaimsIdentity(
            claims, CookieAuthenticationDefaults.AuthenticationScheme, ClaimTypes.Name, ClaimTypes.Role);
        return new ClaimsPrincipal(identity);
    }
}
