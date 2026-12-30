using HospitalMS.Common.Time;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using HospitalMS.Business.Models;
using HospitalMS.Web.Documents;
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

    /// <summary>Signs the browser in, or replaces its sign-in by a new one of the same person.</summary>
    protected void StartSession(AuthResponse auth)
    {
        HttpContext.Session.Clear(); // nothing of a previous user may remain
        HttpContext.Session.SetString("jwt_token", auth.Token);
        HttpContext.Session.SetString("username", auth.Username);
        HttpContext.Session.SetString("role", auth.Role);
        HttpContext.Session.SetString("userId", auth.UserId.ToString());
    }

    /// <summary>Reads part of a page the user's role may not be allowed to see: null when the API refuses it.</summary>
    protected static async Task<T?> GetIfAllowedAsync<T>(HttpClient client, string url, CancellationToken cancellationToken = default)
    {
        using var response = await client.GetAsync(url, cancellationToken);
        if (response.StatusCode == HttpStatusCode.Forbidden) return default;
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<T>(cancellationToken);
    }

    /// <summary>One page of a long list; <paramref name="url"/> is the list's search in the API, and <paramref name="more"/> what else it is limited to.</summary>
    protected static async Task<ListPage<T>> GetPageAsync<T>(
        HttpClient client, string url, ListQuery query, CancellationToken cancellationToken, params (string Key, string? Value)[] more) =>
        new((await client.GetFromJsonAsync<PagedResult<T>>(url + BuildQueryString([
            ("text", query.Text), ("status", query.Status), ("patientId", query.PatientId?.ToString()), ("encounterId", query.EncounterId?.ToString()),
            ("sort", query.Sort), ("desc", query.Desc ? "true" : null), ("page", query.Page.ToString()), .. more]), cancellationToken))!, query);

    /// <summary>Reads the signed-in patient's own data: null when the account has no patient record yet.</summary>
    protected static async Task<T?> GetLinkedAsync<T>(HttpClient client, string url, CancellationToken cancellationToken) where T : class
    {
        using var response = await client.GetAsync(url, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound) return null;
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<T>(cancellationToken);
    }

    /// <summary>Hands a question of a script on the page on to the API, and its answer or message back.</summary>
    protected async Task<IActionResult> PassOnAsync(string url, CancellationToken cancellationToken)
    {
        using var response = await Api().GetAsync(url, cancellationToken);
        Response.Headers.CacheControl = "no-store";
        if (response.IsSuccessStatusCode)
            return Content(await response.Content.ReadAsStringAsync(cancellationToken), "application/json");
        return StatusCode((int)response.StatusCode, new { message = await ApiErrorAsync(response, "This could not be loaded. Please try again.", cancellationToken) });
    }

    /// <summary>The query for a timeline. Dates are days in the hospital; "before" continues an earlier page.</summary>
    protected static string TimelineQuery(HospitalClock clock, string? type, DateOnly? from, DateOnly? to, DateTime? before)
    {
        var until = before ?? (to is { } last ? clock.Day(last).ToUtc : (DateTime?)null);
        return BuildQueryString(("Type", type),
            ("FromUtc", from is { } first ? clock.Day(first).FromUtc.ToString("O") : null),
            ("BeforeUtc", until?.ToUniversalTime().ToString("O")));
    }

    /// <summary>Back to the page a form was on, when that is a page of this site.</summary>
    protected IActionResult Return(string? returnUrl, string fallback) => Redirect(Url.IsLocalUrl(returnUrl) ? returnUrl : fallback);

    /// <summary>
    /// Makes a PDF and shows it in the browser, from where it is printed or saved under <paramref name="name"/>.
    /// It is made anew each time and holds personal data, so nobody on the way keeps a copy.
    /// </summary>
    /// <param name="issuer">The hospital as it was when the document was issued; null for the hospital now.</param>
    private protected async Task<IActionResult> PdfAsync(string name, Func<DocumentContext, Report> make, CancellationToken cancellationToken, HospitalIdentity? issuer = null)
    {
        issuer ??= HttpContext.RequestServices.GetRequiredService<HospitalIdentity>();
        byte[]? logo = null;
        if (issuer.HasLogo)
        {
            using var response = await Api().GetAsync($"/api/hospital-logo/{issuer.Version}", cancellationToken);
            if (response.IsSuccessStatusCode) logo = await response.Content.ReadAsByteArrayAsync(cancellationToken);
        }
        var clock = HttpContext.RequestServices.GetRequiredService<HospitalClock>();
        var pdf = make(new DocumentContext(clock, issuer, logo, HttpContext.Session.GetString("username"))).ToPdf();
        var disposition = new ContentDispositionHeaderValue("inline") { FileName = $"\"{string.Concat(name.Where(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_'))}.pdf\"" };
        Response.Headers.ContentDisposition = disposition.ToString();
        Response.Headers.CacheControl = "no-store";
        return File(pdf, "application/pdf");
    }

    protected string? Role => HttpContext.Session.GetString("role");
    protected Guid? UserId => Guid.TryParse(HttpContext.Session.GetString("userId"), out var id) ? id : null;

    /// <summary>Active staff for pick lists, optionally limited to some roles.</summary>
    protected static async Task<IReadOnlyList<StaffMember>> GetStaffAsync(HttpClient client, CancellationToken cancellationToken, params string[] roles)
        => await client.GetFromJsonAsync<List<StaffMember>>($"/api/staff{BuildQueryString([.. roles.Select(r => ("roles", (string?)r))])}", cancellationToken) ?? [];

    /// <summary>A medication as a form shows it, for example "Amoxicillin (Amoxil) — Tablet 500 mg".</summary>
    protected static string MedicationLabel(MedicationResponse m) =>
        $"{m.GenericName}{(m.BrandName is null ? "" : $" ({m.BrandName})")} — {m.Form} {m.Strength}".TrimEnd();

    /// <summary>One page of the accounts of a role, with the numbers above it.</summary>
    protected async Task<StaffListPage> GetStaffListAsync(string role, ListQuery query, CancellationToken cancellationToken)
    {
        var client = Api();
        var page = GetPageAsync<UserSummary>(client, "/api/users/page", query, cancellationToken, ("role", role));
        var counts = await client.GetFromJsonAsync<IReadOnlyList<RoleCount>>("/api/users/counts", cancellationToken) ?? [];
        return new StaffListPage(await page, counts.FirstOrDefault(c => c.Role == role) ?? new RoleCount(role, 0, 0));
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
