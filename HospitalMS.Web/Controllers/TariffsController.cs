using System.Net;
using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using HospitalMS.Common.Constants;
using HospitalMS.Web.Filters;
using HospitalMS.Web.Models;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.Web.Controllers;

[Route("tariffs")]
[RequireSession(UserRoles.Admin, UserRoles.AccountsManager)]
public sealed class TariffsController(IHttpClientFactory f) : AppController(f)
{
    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken cancellationToken) =>
        View(await Api().GetFromJsonAsync<IReadOnlyList<TariffScheduleResponse>>("/api/tariffs", cancellationToken) ?? []);

    [HttpPost("")]
    [RequireSession(UserRoles.Admin)]
    public async Task<IActionResult> Create(SaveTariffScheduleRequest request, CancellationToken cancellationToken)
    {
        using var response = await Api().PostAsJsonAsync("/api/tariffs", request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            TempData["Error"] = await ApiErrorAsync(response, "The tariff could not be added.", cancellationToken);
            return RedirectToAction(nameof(Index));
        }
        TempData["SuccessMessage"] = "Tariff added. Now upload its files.";
        return RedirectToAction(nameof(Show), new { id = (await response.Content.ReadFromJsonAsync<TariffScheduleResponse>(cancellationToken))!.Id });
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Show(Guid id, [FromQuery] string? section, [FromQuery] ListQuery query, CancellationToken cancellationToken)
    {
        var client = Api();
        using var response = await client.GetAsync($"/api/tariffs/{id}", cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound) return NotFound();
        response.EnsureSuccessStatusCode();
        var schedule = await response.Content.ReadFromJsonAsync<TariffScheduleResponse>(cancellationToken);
        return View(new TariffPage(schedule!, await GetPageAsync<TariffItemResponse>(client, $"/api/tariffs/{id}/items", query, cancellationToken, ("section", section))));
    }

    [HttpPost("{id:guid}")]
    [RequireSession(UserRoles.Admin)]
    public async Task<IActionResult> Save(Guid id, SaveTariffScheduleRequest request, CancellationToken cancellationToken)
    {
        using var response = await Api().PutAsJsonAsync($"/api/tariffs/{id}", request, cancellationToken);
        if (response.IsSuccessStatusCode) TempData["SuccessMessage"] = "Tariff saved.";
        else TempData["Error"] = await ApiErrorAsync(response, "The tariff could not be saved.", cancellationToken);
        return RedirectToAction(nameof(Show), new { id });
    }

    [HttpPost("{id:guid}/delete")]
    [RequireSession(UserRoles.Admin)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        using var response = await Api().DeleteAsync($"/api/tariffs/{id}", cancellationToken);
        if (response.IsSuccessStatusCode)
        {
            TempData["SuccessMessage"] = "Tariff deleted.";
            return RedirectToAction(nameof(Index));
        }
        TempData["Error"] = await ApiErrorAsync(response, "The tariff could not be deleted.", cancellationToken);
        return RedirectToAction(nameof(Show), new { id });
    }

    [HttpPost("{id:guid}/import")]
    [RequireSession(UserRoles.Admin)]
    public async Task<IActionResult> Import(Guid id, [FromForm] string? section, IFormFile? file, CancellationToken cancellationToken)
    {
        if (file is not { Length: > 0 and <= TariffService.MaxFileBytes })
        {
            TempData["Error"] = $"Choose a file of at most {TariffService.MaxFileBytes / 1024 / 1024} MB.";
            return RedirectToAction(nameof(Show), new { id });
        }
        using var content = new MemoryStream();
        await file.CopyToAsync(content, cancellationToken);
        using var response = await Api().PostAsJsonAsync($"/api/tariffs/{id}/import", new ImportTariffRequest(section, file.FileName, content.ToArray()), cancellationToken);
        if (response.IsSuccessStatusCode && await response.Content.ReadFromJsonAsync<TariffImportResult>(cancellationToken) is { } result)
        {
            TempData["SuccessMessage"] = $"{result.Codes} codes read.";
            string[] notes =
            [
                .. result.WithoutAmount > 0 ? [$"{result.WithoutAmount} codes have no amount in the file, for example those by report."] : Array.Empty<string>(),
                .. result.Repeated.Count > 0 ? [$"Listed more than once: {string.Join(", ", result.Repeated.Take(40))}{(result.Repeated.Count > 40 ? " and others" : "")}. For a charge item that was not added from this page, the lowest amount is used."] : Array.Empty<string>(),
                .. result.Remarks
            ];
            // Kept in a cookie, so not more than fits.
            var text = string.Join("\n", notes);
            TempData["ImportNotes"] = text.Length <= 1500 ? text : text[..1500] + "…";
        }
        else TempData["Error"] = await ApiErrorAsync(response, "The file could not be read.", cancellationToken);
        return RedirectToAction(nameof(Show), new { id, section = response.IsSuccessStatusCode ? section : null });
    }

    [HttpPost("{id:guid}/charge-items")]
    [RequireSession(UserRoles.Admin)]
    public async Task<IActionResult> AddChargeItems(Guid id, [FromForm] List<Guid> itemIds, [FromForm] decimal markupPercent, [FromForm] string? returnUrl, CancellationToken cancellationToken)
    {
        using var response = await Api().PostAsJsonAsync($"/api/tariffs/{id}/charge-items", new AddTariffChargesRequest(itemIds, markupPercent), cancellationToken);
        if (response.IsSuccessStatusCode && await response.Content.ReadFromJsonAsync<AddTariffChargesResult>(cancellationToken) is { } result)
        {
            if (result.Added > 0) TempData["SuccessMessage"] = $"{result.Added} charge item{(result.Added == 1 ? "" : "s")} added.";
            if (result.Skipped.Count > 0) TempData["ImportNotes"] = string.Join("\n", result.Skipped.Take(20));
        }
        else TempData["Error"] = await ApiErrorAsync(response, "The charge items could not be added.", cancellationToken);
        return Return(returnUrl, $"/tariffs/{id}");
    }
}
