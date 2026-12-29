using HospitalMS.Business.Models;
using HospitalMS.Web.Filters;
using HospitalMS.Web.Models;
using Microsoft.AspNetCore.Mvc;
using QRCoder;

namespace HospitalMS.Web.Controllers;

/// <summary>The signed-in person's own account: password, email confirmation and authenticator app.</summary>
[Route("account")]
[RequireSession]
public sealed class AccountController(IHttpClientFactory f) : AppController(f)
{
    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken cancellationToken) => View(await GetAsync(cancellationToken));

    [HttpPost("password")]
    public async Task<IActionResult> ChangePassword(string? currentPassword, string? newPassword, string? repeat, CancellationToken cancellationToken)
    {
        if (newPassword != repeat) return Refused("The two new passwords are not the same.");
        using var response = await Api().PostAsJsonAsync("/api/account/password", new ChangePasswordRequest(currentPassword ?? "", newPassword ?? ""), cancellationToken);
        if (!response.IsSuccessStatusCode) return Refused(await ErrorAsync(response, cancellationToken));
        StartSession((await response.Content.ReadFromJsonAsync<AuthResponse>(cancellationToken))!);
        return Done("Your password is changed. You are signed out everywhere else.");
    }

    [HttpPost("verification-email")]
    public async Task<IActionResult> SendVerification(CancellationToken cancellationToken)
    {
        using var response = await Api().PostAsync("/api/account/verification-email", null, cancellationToken);
        return response.IsSuccessStatusCode ? Done("We sent you an email with a link.") : Refused(await ErrorAsync(response, cancellationToken));
    }

    [HttpPost("authenticator/start")]
    public async Task<IActionResult> Start(string? password, CancellationToken cancellationToken)
    {
        using var response = await Api().PostAsJsonAsync("/api/account/second-factor/start", new StartSecondFactorRequest(password ?? ""), cancellationToken);
        if (!response.IsSuccessStatusCode) return Refused(await ErrorAsync(response, cancellationToken));
        var setup = (await response.Content.ReadFromJsonAsync<SecondFactorSetup>(cancellationToken))!;
        return Setup(setup.Secret, setup.Uri);
    }

    [HttpPost("authenticator/confirm")]
    public async Task<IActionResult> Confirm(string? code, string? secret, string? uri, CancellationToken cancellationToken)
    {
        using var response = await Api().PostAsJsonAsync("/api/account/second-factor/confirm", new ConfirmSecondFactorRequest(code ?? ""), cancellationToken);
        if (response.IsSuccessStatusCode)
        {
            var enabled = (await response.Content.ReadFromJsonAsync<SecondFactorEnabled>(cancellationToken))!;
            StartSession(enabled.Session);
            return Codes(enabled.RecoveryCodes);
        }
        var problem = await ErrorAsync(response, cancellationToken);
        // The person scanned it already; the same code on the page lets them check and try again.
        return string.IsNullOrEmpty(secret) || string.IsNullOrEmpty(uri) ? Refused(problem) : Setup(secret, uri, problem);
    }

    [HttpPost("authenticator/disable")]
    public async Task<IActionResult> Disable(string? password, string? code, CancellationToken cancellationToken)
    {
        using var response = await Api().PostAsJsonAsync("/api/account/second-factor/disable", new ProveSecondFactorRequest(password ?? "", code ?? ""), cancellationToken);
        return response.IsSuccessStatusCode ? Done("The authenticator app is no longer needed.") : Refused(await ErrorAsync(response, cancellationToken));
    }

    [HttpPost("authenticator/recovery-codes")]
    public async Task<IActionResult> RecoveryCodes(string? password, string? code, CancellationToken cancellationToken)
    {
        using var response = await Api().PostAsJsonAsync("/api/account/second-factor/recovery-codes", new ProveSecondFactorRequest(password ?? "", code ?? ""), cancellationToken);
        return response.IsSuccessStatusCode
            ? Codes((await response.Content.ReadFromJsonAsync<IReadOnlyList<string>>(cancellationToken))!)
            : Refused(await ErrorAsync(response, cancellationToken));
    }

    // Secrets are shown in the answer itself: a redirect would have to keep them in a cookie or in the session.
    private ViewResult Setup(string secret, string uri, string? problem = null)
    {
        Response.Headers.CacheControl = "no-store";
        ViewData["Uri"] = uri;
        using var data = QRCodeGenerator.GenerateQrCode(uri, QRCodeGenerator.ECCLevel.M);
        using var svg = new SvgQRCode(data);
        return View("Authenticator", new AuthenticatorPage(string.Join(' ', secret.Replace(" ", "").Chunk(4).Select(c => new string(c))), svg.GetGraphic(4), problem));
    }

    private ViewResult Codes(IReadOnlyList<string> codes)
    {
        Response.Headers.CacheControl = "no-store";
        return View("RecoveryCodes", codes);
    }

    private async Task<MyAccount> GetAsync(CancellationToken cancellationToken) => (await Api().GetFromJsonAsync<MyAccount>("/api/account", cancellationToken))!;

    private static Task<string> ErrorAsync(HttpResponseMessage response, CancellationToken cancellationToken) =>
        ApiErrorAsync(response, "This did not work. Please try again.", cancellationToken);

    private RedirectToActionResult Done(string message)
    {
        TempData["SuccessMessage"] = message;
        return RedirectToAction(nameof(Index));
    }

    private RedirectToActionResult Refused(string message)
    {
        TempData["Error"] = message;
        return RedirectToAction(nameof(Index));
    }
}
