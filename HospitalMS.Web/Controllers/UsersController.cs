using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using HospitalMS.Web.Filters;
using HospitalMS.Web.Models;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.Web.Controllers;

/// <summary>Accounts, for Admins. The API checks the role with every request.</summary>
[Route("users")]
[RequireSession]
public sealed class UsersController(IHttpClientFactory f) : AppController(f)
{
    [HttpGet("")]
    public async Task<IActionResult> Index([FromQuery] AccountQuery query, CancellationToken cancellationToken)
    {
        var url = "/api/users/search" + BuildQueryString(
            ("text", query.Text), ("role", query.Role), ("active", query.Active?.ToString()), ("page", query.Page.ToString()));
        return View(new AccountListPage((await Api().GetFromJsonAsync<PagedResult<AccountRow>>(url, cancellationToken))!, query));
    }

    [HttpGet("{id:guid}")]
    public Task<IActionResult> Details(Guid id, CancellationToken cancellationToken, [FromQuery] int page = 1) => ShowAsync(id, page, null, cancellationToken);

    [HttpGet("{id:guid}/edit")]
    public async Task<IActionResult> Edit(Guid id, CancellationToken cancellationToken)
    {
        var u = (await Api().GetFromJsonAsync<UserSummary>($"/api/users/{id}", cancellationToken))!;
        ViewData["Username"] = u.Username;
        return View(new UpdateUserProfileRequest(
            u.FirstName, u.LastName, u.PhoneNumber, u.AddressLine1, u.City, u.PostalCode, u.Country, u.Specialization, u.LicenseNumber, u.Bio));
    }

    [HttpPost("{id:guid}/edit")]
    public async Task<IActionResult> Edit(Guid id, UpdateUserProfileRequest request, string? username, CancellationToken cancellationToken)
    {
        ViewData["Username"] = username;
        if (!ModelState.IsValid) return View(request);
        using var response = await Api().PutAsJsonAsync($"/api/users/{id}/profile", request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            ModelState.AddModelError(string.Empty, await ApiErrorAsync(response, "The profile could not be saved.", cancellationToken));
            return View(request);
        }
        TempData["SuccessMessage"] = "The profile is saved.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost("{id:guid}/active")]
    public Task<IActionResult> SetActive(Guid id, bool active, CancellationToken cancellationToken) =>
        DoAsync(id, api => api.PutAsJsonAsync($"/api/users/{id}/active", new SetActiveRequest(active), cancellationToken),
            active ? "The account is active again." : "The account is deactivated and signed out.", cancellationToken);

    [HttpPost("{id:guid}/email")]
    public Task<IActionResult> ChangeEmail(Guid id, string? email, CancellationToken cancellationToken) =>
        DoAsync(id, api => api.PutAsJsonAsync($"/api/users/{id}/email", new ChangeEmailRequest(email ?? ""), cancellationToken), "The email address is saved.", cancellationToken);

    [HttpPost("{id:guid}/end-sessions")]
    public Task<IActionResult> EndSessions(Guid id, CancellationToken cancellationToken) =>
        DoAsync(id, api => api.PostAsync($"/api/users/{id}/end-sessions", null, cancellationToken), "The account is signed out everywhere.", cancellationToken);

    [HttpPost("{id:guid}/reset-second-factor")]
    public Task<IActionResult> ResetSecondFactor(Guid id, CancellationToken cancellationToken) =>
        DoAsync(id, api => api.PostAsync($"/api/users/{id}/reset-second-factor", null, cancellationToken), "The authenticator app is removed.", cancellationToken);

    [HttpPost("{id:guid}/reset-password")]
    public async Task<IActionResult> ResetPassword(Guid id, bool sendEmail, CancellationToken cancellationToken)
    {
        using var response = await Api().PostAsJsonAsync($"/api/users/{id}/reset-password", new AdminResetRequest(sendEmail), cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            TempData["Error"] = await ApiErrorAsync(response, "The password could not be reset.", cancellationToken);
            return RedirectToAction(nameof(Details), new { id });
        }

        var result = (await response.Content.ReadFromJsonAsync<AdminResetResponse>(cancellationToken))!;
        if (result.Token is null)
        {
            TempData["SuccessMessage"] = "The link is sent.";
            return RedirectToAction(nameof(Details), new { id });
        }
        // Shown in this answer only. A redirect would have to keep the link somewhere.
        return await ShowAsync(id, 1, result, cancellationToken);
    }

    private async Task<IActionResult> ShowAsync(Guid id, int page, AdminResetResponse? reset, CancellationToken cancellationToken)
    {
        var client = Api();
        var details = client.GetFromJsonAsync<AccountDetails>($"/api/users/{id}/details", cancellationToken);
        var activity = client.GetFromJsonAsync<PagedResult<AuditEntryResponse>>($"/api/users/{id}/activity?page={page}", cancellationToken);
        await Task.WhenAll(details, activity);

        // This is the Admin's own address of the site, so it fits whoever gets the link from them.
        var link = reset?.Token is { } token ? $"{Request.Scheme}://{Request.Host}{Request.PathBase}{AccountRecoveryService.ResetPath}#{token}" : null;
        if (link is not null) Response.Headers.CacheControl = "no-store";
        return View("Details", new AccountPage((await details)!, (await activity)!, id == UserId, link, reset?.ExpiresAtUtc));
    }

    private async Task<IActionResult> DoAsync(Guid id, Func<HttpClient, Task<HttpResponseMessage>> send, string done, CancellationToken cancellationToken)
    {
        using var response = await send(Api());
        if (response.IsSuccessStatusCode) TempData["SuccessMessage"] = done;
        else TempData["Error"] = await ApiErrorAsync(response, "This did not work. Please try again.", cancellationToken);
        return RedirectToAction(nameof(Details), new { id });
    }
}
