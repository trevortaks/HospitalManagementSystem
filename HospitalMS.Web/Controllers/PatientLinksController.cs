using HospitalMS.Business.Models;
using HospitalMS.Common.Constants;
using HospitalMS.Web.Filters;
using HospitalMS.Web.Models;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.Web.Controllers;

/// <summary>Where the front desk checks who a new patient account belongs to.</summary>
[Route("patient-links")]
[RequireSession(UserRoles.Admin, UserRoles.Receptionist)]
public sealed class PatientLinksController(IHttpClientFactory f) : AppController(f)
{
    private const string ApiPath = "/api/patient-link-requests";

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var client = Api();
        var pending = client.GetFromJsonAsync<IReadOnlyList<PatientLinkReviewResponse>>($"{ApiPath}/pending", cancellationToken);
        var reviewed = client.GetFromJsonAsync<IReadOnlyList<PatientLinkReviewResponse>>($"{ApiPath}/reviewed", cancellationToken);
        await Task.WhenAll(pending, reviewed);
        return View(new PatientLinksViewModel(await pending ?? [], await reviewed ?? []));
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Review(Guid id, Guid? patientId, CancellationToken cancellationToken)
    {
        var client = Api();
        var pending = await client.GetFromJsonAsync<IReadOnlyList<PatientLinkReviewResponse>>($"{ApiPath}/pending", cancellationToken) ?? [];
        if (pending.SingleOrDefault(r => r.Id == id) is not { } request)
        {
            TempData["Error"] ??= "That request is no longer waiting.";
            return RedirectToAction(nameof(Index));
        }

        return View(new PatientLinkReviewViewModel(request, await GetPatientPickerAsync(client, patientId, cancellationToken)));
    }

    [HttpPost("{id:guid}/approve")]
    public async Task<IActionResult> Approve(Guid id, ApprovePatientLinkRequest request, CancellationToken cancellationToken)
    {
        var response = await Api().PostAsJsonAsync($"{ApiPath}/{id}/approve", request, cancellationToken);
        if (response.IsSuccessStatusCode)
        {
            TempData["SuccessMessage"] = "The account is linked. The patient can now use the portal.";
            return RedirectToAction(nameof(Index));
        }

        TempData["Error"] = await ApiErrorAsync(response, "The account could not be linked.", cancellationToken);
        return RedirectToAction(nameof(Review), new { id, patientId = request.PatientId });
    }

    [HttpPost("{id:guid}/reject")]
    public async Task<IActionResult> Reject(Guid id, PatientLinkReasonRequest request, CancellationToken cancellationToken)
    {
        var response = await Api().PostAsJsonAsync($"{ApiPath}/{id}/reject", request, cancellationToken);
        if (response.IsSuccessStatusCode)
        {
            TempData["SuccessMessage"] = "Request declined. The patient sees your reason.";
            return RedirectToAction(nameof(Index));
        }

        TempData["Error"] = await ApiErrorAsync(response, "The request could not be declined.", cancellationToken);
        return RedirectToAction(nameof(Review), new { id });
    }

    [HttpPost("{id:guid}/revoke")]
    [RequireSession(UserRoles.Admin)]
    public async Task<IActionResult> Revoke(Guid id, PatientLinkReasonRequest request, CancellationToken cancellationToken)
    {
        var response = await Api().PostAsJsonAsync($"{ApiPath}/{id}/revoke", request, cancellationToken);
        if (response.IsSuccessStatusCode)
            TempData["SuccessMessage"] = "Link removed. The account can no longer see the patient's record.";
        else
            TempData["Error"] = await ApiErrorAsync(response, "The link could not be removed.", cancellationToken);
        return RedirectToAction(nameof(Index));
    }
}
