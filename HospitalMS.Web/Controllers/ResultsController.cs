using HospitalMS.Business.Models;
using HospitalMS.Common.Constants;
using HospitalMS.Web.Filters;
using HospitalMS.Web.Models;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.Web.Controllers;

/// <summary>Lab and imaging orders by how far they are, and the doctor's review of the results.</summary>
[Route("results")]
[RequireSession(UserRoles.Admin, UserRoles.Doctor, UserRoles.Nurse, UserRoles.LabTechnician, UserRoles.Radiologist)]
public sealed class ResultsController(IHttpClientFactory f) : AppController(f)
{
    [HttpGet]
    public async Task<IActionResult> Index(ResultFilter filter, CancellationToken cancellationToken, int page = 1)
    {
        // Each role starts with the work that waits for it.
        if (!Request.Query.ContainsKey("State"))
            filter = filter with { State = Role is UserRoles.LabTechnician or UserRoles.Radiologist ? ResultState.AwaitingProcessing : ResultState.AwaitingReview };

        var client = Api();
        var worklist = (await client.GetFromJsonAsync<ResultWorklist>("/api/results" + BuildQueryString(
            ("Kind", filter.Kind), ("State", filter.State), ("PatientId", filter.PatientId?.ToString()),
            ("OrderedByUserId", filter.Mine ? UserId?.ToString() : null), ("Page", page.ToString())), cancellationToken))!;
        var patient = filter.PatientId is null ? null : await GetPatientPickerAsync(client, filter.PatientId, cancellationToken);
        return View(new ResultsPage(worklist, filter, patient));
    }

    [HttpPost("{kind}/{id:guid}/review")]
    [RequireSession(UserRoles.Admin, UserRoles.Doctor)]
    public async Task<IActionResult> Review(string kind, Guid id, string? returnUrl, CancellationToken cancellationToken)
    {
        using var response = await Api().PostAsync($"/api/results/{Uri.EscapeDataString(kind)}/{id}/review", null, cancellationToken);
        if (response.IsSuccessStatusCode)
            TempData["SuccessMessage"] = "Marked as reviewed.";
        else
            TempData["Error"] = await ApiErrorAsync(response, "The review could not be saved.", cancellationToken);
        return Return(returnUrl, "/results");
    }
}
