using HospitalMS.Business.Models;
using HospitalMS.Common.Constants;
using HospitalMS.Web.Documents;
using HospitalMS.Web.Filters;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.Web.Controllers;

[Route("lab")]
[RequireSession]
public sealed class LabController(IHttpClientFactory f) : AppController(f)
{

    // ── Panels ───────────────────────────────────────────────────────────────

    [HttpGet("panels")]
    public async Task<IActionResult> Panels(CancellationToken cancellationToken)
    {
        var client = Api();
        var panels = await client.GetFromJsonAsync<IReadOnlyList<LabOrderPanelResponse>>(
            "/api/lab-panels", cancellationToken) ?? [];
        return View(panels);
    }

    [HttpGet("panels/create")]
    [RequireSession(UserRoles.Admin)]
    public IActionResult CreatePanel() =>
        View(new CreateLabOrderPanelRequest(string.Empty, string.Empty));

    [HttpPost("panels/create")]
    [RequireSession(UserRoles.Admin)]
    public async Task<IActionResult> CreatePanel(CreateLabOrderPanelRequest request, CancellationToken cancellationToken)
    {
        var client = Api();
        var response = await client.PostAsJsonAsync("/api/lab-panels", request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            ModelState.AddModelError(string.Empty, "Failed to create panel.");
            return View(request);
        }
        return RedirectToAction(nameof(Panels));
    }

    [HttpPost("panels/{id:guid}/toggle-active")]
    public async Task<IActionResult> TogglePanelActive(Guid id, CancellationToken cancellationToken)
    {
        var client = Api();
        await client.PatchAsync($"/api/lab-panels/{id}/toggle-active", null, cancellationToken);
        return RedirectToAction(nameof(Panels));
    }

    // ── Orders ───────────────────────────────────────────────────────────────

    [HttpGet("orders")]
    public async Task<IActionResult> Orders([FromQuery] ListQuery query, CancellationToken cancellationToken) =>
        View(await GetPageAsync<LabOrderResponse>(Api(), "/api/lab-orders/search", query, cancellationToken));

    [HttpGet("orders/{id:guid}/report")]
    public async Task<IActionResult> Report(Guid id, CancellationToken cancellationToken) =>
        View(await Api().GetFromJsonAsync<LabOrderResponse>($"/api/lab-orders/{id}", cancellationToken));

    [HttpGet("orders/{id:guid}/report/pdf")]
    public async Task<IActionResult> ReportPdf(Guid id, CancellationToken cancellationToken)
    {
        var order = (await Api().GetFromJsonAsync<LabOrderResponse>($"/api/lab-orders/{id}", cancellationToken))!;
        return await PdfAsync($"laboratory-report-{order.PatientMrn}-{order.PanelCode}", x => ClinicalDocuments.LabReport(x, order), cancellationToken);
    }

    [HttpGet("orders/create")]
    [RequireSession(UserRoles.Admin, UserRoles.Doctor)]
    public async Task<IActionResult> CreateOrder(
        [FromQuery] Guid? encounterId,
        [FromQuery] Guid? patientId,
        CancellationToken cancellationToken)
    {
        var client = Api();
        var panels = await client.GetFromJsonAsync<IReadOnlyList<LabOrderPanelResponse>>(
            "/api/lab-panels?activeOnly=true", cancellationToken) ?? [];
        var users = await GetStaffAsync(client, cancellationToken);

        ViewBag.Panels = panels;
        ViewBag.Doctors = users.Where(u => u.Role == "Doctor").ToList();
        ViewBag.PatientPicker = await GetPatientPickerAsync(client, patientId, cancellationToken);

        return View(new CreateLabOrderRequest(
            encounterId ?? Guid.Empty,
            patientId ?? Guid.Empty,
            Guid.Empty, Guid.Empty));
    }

    [HttpPost("orders/create")]
    [RequireSession(UserRoles.Admin, UserRoles.Doctor)]
    public async Task<IActionResult> CreateOrder(CreateLabOrderRequest request, CancellationToken cancellationToken)
    {
        var client = Api();
        var response = await client.PostAsJsonAsync("/api/lab-orders", request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            ModelState.AddModelError(string.Empty, "Failed to create lab order.");
            var panels = await client.GetFromJsonAsync<IReadOnlyList<LabOrderPanelResponse>>("/api/lab-panels?activeOnly=true", cancellationToken) ?? [];
            var users  = await GetStaffAsync(client, cancellationToken);
            ViewBag.Panels  = panels;
            ViewBag.PatientPicker = await GetPatientPickerAsync(client, request.PatientId, cancellationToken);
            ViewBag.Doctors = users.Where(u => u.Role == "Doctor").ToList();
            return View(request);
        }
        return RedirectToAction(nameof(Orders), new { patientId = request.PatientId });
    }

    [HttpGet("orders/{id:guid}")]
    public async Task<IActionResult> OrderDetail(Guid id, CancellationToken cancellationToken)
    {
        var client = Api();
        var order = await client.GetFromJsonAsync<LabOrderResponse>($"/api/lab-orders/{id}", cancellationToken);
        if (order is null) return NotFound();

        return View(order);
    }

    [HttpPost("orders/{id:guid}/collect")]
    public async Task<IActionResult> CollectOrder(Guid id, CancellationToken cancellationToken)
    {
        var client = Api();
        using var response = await client.PatchAsync($"/api/lab-orders/{id}/collect", null, cancellationToken);
        if (!response.IsSuccessStatusCode) TempData["Error"] = await ApiErrorAsync(response, "The order could not be changed.", cancellationToken);
        return RedirectToAction(nameof(OrderDetail), new { id });
    }

    [HttpPost("orders/{id:guid}/cancel")]
    public async Task<IActionResult> CancelOrder(Guid id, Guid? patientId, CancellationToken cancellationToken)
    {
        var client = Api();
        using var response = await client.PatchAsync($"/api/lab-orders/{id}/cancel", null, cancellationToken);
        if (response.IsSuccessStatusCode) TempData["SuccessMessage"] = "Lab order cancelled.";
        else TempData["Error"] = await ApiErrorAsync(response, "The order could not be cancelled.", cancellationToken);
        return RedirectToAction(nameof(Orders), new { patientId });
    }

    [HttpPost("orders/{id:guid}/results")]
    public async Task<IActionResult> AddResult(Guid id, AddLabResultRequest request, CancellationToken cancellationToken)
    {
        var client = Api();
        using var response = await client.PostAsJsonAsync($"/api/lab-orders/{id}/results", request, cancellationToken);
        if (!response.IsSuccessStatusCode) TempData["Error"] = await ApiErrorAsync(response, "The result could not be saved.", cancellationToken);
        return RedirectToAction(nameof(OrderDetail), new { id });
    }


}
