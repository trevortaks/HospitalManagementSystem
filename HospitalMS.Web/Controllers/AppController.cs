using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using HospitalMS.Business.Models;
using HospitalMS.Web.Models;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.Web.Controllers;

public abstract class AppController(IHttpClientFactory httpClientFactory) : Controller
{
    protected HttpClient Api()
    {
        var client = httpClientFactory.CreateClient("HospitalAPI");
        var token  = HttpContext.Session.GetString("jwt_token");
        if (!string.IsNullOrEmpty(token))
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    /// <summary>
    /// Turns a failed API response into a message fit for a toast: the API's own
    /// message when it sent one (either <c>{ "message": "..." }</c> or a plain string),
    /// otherwise <paramref name="fallback"/>.
    /// </summary>
    protected static async Task<string> ApiErrorAsync(HttpResponseMessage response, string fallback, CancellationToken cancellationToken = default)
    {
        if (response.StatusCode == HttpStatusCode.Forbidden)
            return "You don't have permission to do that.";

        var body = (await response.Content.ReadAsStringAsync(cancellationToken)).Trim();
        if (body.Length == 0) return fallback;

        try
        {
            using var doc = JsonDocument.Parse(body);
            var root = doc.RootElement;
            if (root.ValueKind == JsonValueKind.String)
                return root.GetString() is { Length: > 0 } str ? str : fallback;
            if (root.ValueKind == JsonValueKind.Object
                && root.TryGetProperty("message", out var msg)
                && msg.ValueKind == JsonValueKind.String)
                return msg.GetString() is { Length: > 0 } m ? m : fallback;
            return fallback;
        }
        catch (JsonException)
        {
            // Plain-text body (e.g. BadRequest("...") with a text/plain content type).
            return body.Length <= 200 ? body : fallback;
        }
    }

    protected static string BuildQueryString(params (string key, string? value)[] pairs)
    {
        var parts = pairs
            .Where(p => !string.IsNullOrEmpty(p.value))
            .Select(p => $"{p.key}={Uri.EscapeDataString(p.value!)}");
        var qs = string.Join("&", parts);
        return string.IsNullOrEmpty(qs) ? string.Empty : $"?{qs}";
    }

    /// <summary>The signed-in user's id, or <see cref="Guid.Empty"/>.</summary>
    protected Guid CurrentUserId() =>
        Guid.TryParse(HttpContext.Session.GetString("userId"), out var id) ? id : Guid.Empty;

    /// <summary>Reads something the user's role may not see or that may not exist: null on 403 or 404.</summary>
    protected static async Task<T?> GetOrDefaultAsync<T>(HttpClient client, string url, CancellationToken cancellationToken = default)
    {
        using var response = await client.GetAsync(url, cancellationToken);
        if (response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.NotFound) return default;
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<T>(cancellationToken);
    }

    /// <summary>
    /// Users with one of <paramref name="roles"/> for a pick list. Only administrators may list
    /// users, so everyone else is offered just themselves, when their own role qualifies.
    /// </summary>
    protected async Task<IReadOnlyList<UserSummary>> GetUsersOrSelfAsync(HttpClient client, CancellationToken cancellationToken, params string[] roles)
    {
        var users = await GetOrDefaultAsync<List<UserSummary>>(client, "/api/users", cancellationToken)
            ?? [new UserSummary(CurrentUserId(), HttpContext.Session.GetString("username") ?? string.Empty, string.Empty,
                    HttpContext.Session.GetString("role") ?? string.Empty, true, default)];
        return [.. users.Where(u => roles.Contains(u.Role))];
    }

    /// <summary>
    /// The encounter to order for when <paramref name="encounterId"/> is an open one, otherwise
    /// the open encounters to choose from, limited to <paramref name="patientId"/> when given.
    /// </summary>
    protected static async Task<EncounterPicker> GetEncounterPickerAsync(
        HttpClient client, Guid? encounterId, Guid? patientId, CancellationToken cancellationToken)
    {
        string? notice = null;
        if (encounterId is { } id && id != Guid.Empty)
        {
            var encounter = await GetOrDefaultAsync<EncounterResponse>(client, $"/api/encounters/{id}", cancellationToken);
            if (encounter is { IsClosed: false }) return new EncounterPicker(encounter, []);
            notice = encounter is null ? "That encounter was not found." : "That encounter is closed.";
        }

        var qs = BuildQueryString(("isClosed", "false"), ("patientId", patientId?.ToString()));
        var open = await GetOrDefaultAsync<List<EncounterResponse>>(client, $"/api/encounters{qs}", cancellationToken) ?? [];
        return new EncounterPicker(null, open, notice);
    }

    /// <summary>Reports a form posted without a usable encounter next to the encounter pick list.</summary>
    protected void AddEncounterError()
    {
        ModelState.Remove("EncounterId"); // drops the binder's "The value '' is invalid."
        ModelState.AddModelError("EncounterId", "Select an open encounter.");
    }
}
