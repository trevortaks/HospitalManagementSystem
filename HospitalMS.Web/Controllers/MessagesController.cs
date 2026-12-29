using HospitalMS.Business.Models;
using HospitalMS.Common.Constants;
using HospitalMS.Web.Filters;
using HospitalMS.Web.Models;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.Web.Controllers;

/// <summary>Emails and text messages, for Admins: what is sent, in which words, and what became of each.</summary>
[RequireSession(UserRoles.Admin)]
public sealed class MessagesController(IHttpClientFactory f) : AppController(f)
{
    [HttpGet("messages")]
    public async Task<IActionResult> Index([FromQuery] ListQuery query, string? channel, CancellationToken cancellationToken) =>
        View(await GetPageAsync<OutboxRow>(Api(), "/api/messages", query, cancellationToken, ("channel", channel)));

    [HttpPost("messages/{id:guid}/retry")]
    public Task<IActionResult> Retry(Guid id, string? returnUrl, CancellationToken cancellationToken) =>
        DoAsync($"/api/messages/{id}/retry", "The message is tried again now.", returnUrl, cancellationToken);

    [HttpPost("messages/{id:guid}/set-aside")]
    public Task<IActionResult> SetAside(Guid id, string? returnUrl, CancellationToken cancellationToken) =>
        DoAsync($"/api/messages/{id}/set-aside", "The message is set aside.", returnUrl, cancellationToken);

    [HttpPost("messages/set-aside")]
    public Task<IActionResult> SetAllAside(CancellationToken cancellationToken) =>
        DoAsync("/api/messages/set-aside", "All failed messages are set aside.", null, cancellationToken);

    private async Task<IActionResult> DoAsync(string url, string done, string? returnUrl, CancellationToken cancellationToken)
    {
        using var response = await Api().PostAsync(url, null, cancellationToken);
        if (response.IsSuccessStatusCode) TempData["SuccessMessage"] = done;
        else TempData["Error"] = await ApiErrorAsync(response, "This did not work. Please try again.", cancellationToken);
        return Return(returnUrl, "/messages");
    }

    [HttpGet("settings/messages")]
    public Task<IActionResult> Settings(CancellationToken cancellationToken) => ShowAsync(cancellationToken);

    [HttpPost("settings/messages")]
    public async Task<IActionResult> Settings(
        [Bind(Prefix = "Form")] MessageChoicesForm form, [Bind(Prefix = "Previous")] MessageChoicesForm previous, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid) return await ShowAsync(cancellationToken, form.ToChoices(), "Enter a whole number of hours.");
        using var response = await Api().PutAsJsonAsync("/api/messages/settings", new UpdateMessageChoicesRequest(form.ToChoices(), previous.ToChoices()), cancellationToken);
        if (!response.IsSuccessStatusCode)
            return await ShowAsync(cancellationToken, form.ToChoices(), await ApiErrorAsync(response, "The choices could not be saved.", cancellationToken));
        TempData["SuccessMessage"] = "The choices are saved. They count from now on.";
        return RedirectToAction(nameof(Settings));
    }

    [HttpPost("settings/messages/words")]
    public async Task<IActionResult> Words(MessageTemplateForm form, bool builtIn, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid) return RedirectToAction(nameof(Settings));
        var url = $"/api/messages/templates/{Uri.EscapeDataString(form.Channel)}/{Uri.EscapeDataString(form.Kind)}";
        using var response = await Api().PutAsJsonAsync(url, new UpdateMessageTemplateRequest(
            builtIn ? null : form.Subject, builtIn ? null : form.Text, form.PreviousSubject, form.PreviousText), cancellationToken);
        if (!response.IsSuccessStatusCode)
            return await ShowAsync(cancellationToken, template: form, templateError: await ApiErrorAsync(response, "The words could not be saved.", cancellationToken));
        TempData["SuccessMessage"] = builtIn ? "The built-in words are used again." : "The words are saved.";
        return RedirectToAction(nameof(Settings));
    }

    private async Task<IActionResult> ShowAsync(
        CancellationToken cancellationToken, MessageChoices? form = null, string? error = null, MessageTemplateForm? template = null, string? templateError = null)
    {
        var saved = (await Api().GetFromJsonAsync<MessageSettingsResponse>("/api/messages/settings", cancellationToken))!;
        return View("Settings", new MessageSettingsPage(saved, form ?? saved.Choices, error, template, templateError));
    }
}
