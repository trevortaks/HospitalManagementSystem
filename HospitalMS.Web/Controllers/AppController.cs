using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using HospitalMS.Business;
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

    /// <summary>Reads part of a page the user's role may not be allowed to see: null when the API refuses it.</summary>
    protected static async Task<T?> GetIfAllowedAsync<T>(HttpClient client, string url, CancellationToken cancellationToken = default)
    {
        using var response = await client.GetAsync(url, cancellationToken);
        if (response.StatusCode == HttpStatusCode.Forbidden) return default;
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<T>(cancellationToken);
    }

    /// <summary>Null when the API does not have it.</summary>
    protected static async Task<T?> GetIfFoundAsync<T>(HttpClient client, string url, CancellationToken cancellationToken) where T : class
    {
        using var response = await client.GetAsync(url, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound) return null;
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<T>(cancellationToken);
    }

    /// <summary>Reads the signed-in patient's own data: null when the account has no patient record yet.</summary>
    protected static Task<T?> GetLinkedAsync<T>(HttpClient client, string url, CancellationToken cancellationToken) where T : class =>
        GetIfFoundAsync<T>(client, url, cancellationToken);

    /// <summary>Passes a doctor's availability on to js/free-times.js.</summary>
    protected async Task<IActionResult> FreeTimesAsync(HttpResponseMessage response, HospitalTime time, CancellationToken cancellationToken)
    {
        if (!response.IsSuccessStatusCode) return StatusCode((int)response.StatusCode);
        var availability = await response.Content.ReadFromJsonAsync<DoctorAvailabilityResponse>(cancellationToken);
        return Json(FreeTimes.From(availability!, time));
    }

    /// <summary>Active staff for pick lists, optionally limited to some roles.</summary>
    protected static async Task<IReadOnlyList<StaffMember>> GetStaffAsync(HttpClient client, CancellationToken cancellationToken, params string[] roles)
    {
        var staff = await client.GetFromJsonAsync<List<StaffMember>>("/api/staff", cancellationToken) ?? [];
        return roles.Length == 0 ? staff : [.. staff.Where(s => roles.Contains(s.Role))];
    }

    /// <summary>The starting value of a form's patient search box: empty unless a patient is already known.</summary>
    protected static async Task<PatientPicker> GetPatientPickerAsync(HttpClient client, Guid? id, CancellationToken cancellationToken)
    {
        if (id is null || id == Guid.Empty) return new PatientPicker();
        var patient = await client.GetFromJsonAsync<PatientSearchResult>($"/api/pick-lists/patients/{id}", cancellationToken);
        return new PatientPicker(id, PatientPicker.LabelFor(patient!));
    }

    /// <summary>
    /// Turns a failed API response into a message fit for a toast: the API's own
    /// message when it sent one (<c>{ "message": "..." }</c>, <c>{ "error": "..." }</c> or a plain string),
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
                && (root.TryGetProperty("message", out var msg) || root.TryGetProperty("error", out msg))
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
}
