using System.Net;
using HospitalMS.Business.Models;
using HospitalMS.Common.Constants;
using HospitalMS.Common.Time;
using HospitalMS.Web.Documents;
using HospitalMS.Web.Filters;
using HospitalMS.Web.Models;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.Web.Controllers;

[Route("inpatients")]
[RequireSession(UserRoles.Admin, UserRoles.Doctor, UserRoles.Nurse)]
public sealed class InpatientsController(IHttpClientFactory f, HospitalClock clock) : AppController(f)
{
    private const string ApiUrl = "/api/inpatients";

    // ── Lists ────────────────────────────────────────────────────────────────

    [HttpGet("")]
    public async Task<IActionResult> Index([FromQuery] Guid? wardId, [FromQuery] bool mine, CancellationToken cancellationToken)
    {
        var client = Api();
        mine = mine && Role == UserRoles.Doctor;
        var patients = client.GetFromJsonAsync<IReadOnlyList<InpatientRow>>(
            ApiUrl + BuildQueryString(("wardId", wardId?.ToString()), ("doctorUserId", mine ? UserId?.ToString() : null)), cancellationToken);
        return View(new InpatientsPage(await patients ?? [], await GetWardsAsync(client, cancellationToken), wardId, mine));
    }

    [HttpGet("past")]
    public async Task<IActionResult> Past([FromQuery] string? text, [FromQuery] int page = 1, CancellationToken cancellationToken = default) =>
        View(new PastStaysPage((await Api().GetFromJsonAsync<PagedResult<InpatientRow>>(
            $"{ApiUrl}/past{BuildQueryString(("text", text), ("page", page.ToString()))}", cancellationToken))!, text));

    [HttpGet("medication")]
    public async Task<IActionResult> Medication([FromQuery] Guid? wardId, CancellationToken cancellationToken)
    {
        var client = Api();
        var doses = client.GetFromJsonAsync<IReadOnlyList<DueDose>>($"{ApiUrl}/medication-due{BuildQueryString(("wardId", wardId?.ToString()))}", cancellationToken);
        return View(new MedicationRoundPage(await doses ?? [], await GetWardsAsync(client, cancellationToken), wardId, Role is UserRoles.Doctor or UserRoles.Nurse));
    }

    private static async Task<IReadOnlyList<WardResponse>> GetWardsAsync(HttpClient client, CancellationToken cancellationToken) =>
        await client.GetFromJsonAsync<IReadOnlyList<WardResponse>>("/api/wards?activeOnly=true", cancellationToken) ?? [];

    // ── Admission ────────────────────────────────────────────────────────────

    [HttpGet("admit")]
    public Task<IActionResult> Admit([FromQuery] Guid? patientId, [FromQuery] Guid? bedId, CancellationToken cancellationToken) =>
        AdmitFormAsync(patientId, bedId, null, null, null, cancellationToken);

    [HttpPost("admit")]
    public async Task<IActionResult> Admit([FromForm] Guid patientId, [FromForm] Guid bedId, [FromForm] Guid? doctorUserId, [FromForm] string? reason, CancellationToken cancellationToken)
    {
        using var response = await Api().PostAsJsonAsync(ApiUrl, new AdmitPatientRequest(patientId, bedId, doctorUserId, reason ?? ""), cancellationToken);
        if (!response.IsSuccessStatusCode)
            return await AdmitFormAsync(patientId, bedId, doctorUserId, reason, await ApiErrorAsync(response, "The patient could not be admitted.", cancellationToken), cancellationToken);
        TempData["SuccessMessage"] = "Patient admitted.";
        return await ToNewStayAsync(response, cancellationToken);
    }

    private async Task<IActionResult> AdmitFormAsync(Guid? patientId, Guid? bedId, Guid? doctorUserId, string? reason, string? error, CancellationToken cancellationToken)
    {
        var client = Api();
        return View("Admit", new AdmitPage(
            await GetPatientPickerAsync(client, patientId, cancellationToken),
            await client.GetFromJsonAsync<IReadOnlyList<BedResponse>>("/api/beds/free", cancellationToken) ?? [],
            await GetStaffAsync(client, cancellationToken, UserRoles.Doctor), bedId, DefaultDoctor(doctorUserId), reason, error));
    }

    private Guid? DefaultDoctor(Guid? chosen) => chosen ?? (Role == UserRoles.Doctor ? UserId : null);

    [HttpGet("register/{allocationId:guid}")]
    public Task<IActionResult> Register(Guid allocationId, CancellationToken cancellationToken) => RegisterFormAsync(allocationId, null, null, null, cancellationToken);

    [HttpPost("register/{allocationId:guid}")]
    public async Task<IActionResult> Register(Guid allocationId, [FromForm] Guid? doctorUserId, [FromForm] string? reason, CancellationToken cancellationToken)
    {
        using var response = await Api().PostAsJsonAsync($"{ApiUrl}/register/{allocationId}", new RegisterStayRequest(doctorUserId, reason ?? ""), cancellationToken);
        if (!response.IsSuccessStatusCode)
            return await RegisterFormAsync(allocationId, doctorUserId, reason, await ApiErrorAsync(response, "The stay could not be saved.", cancellationToken), cancellationToken);
        TempData["SuccessMessage"] = "The stay is registered.";
        return await ToNewStayAsync(response, cancellationToken);
    }

    private async Task<IActionResult> RegisterFormAsync(Guid allocationId, Guid? doctorUserId, string? reason, string? error, CancellationToken cancellationToken)
    {
        var client = Api();
        var row = (await client.GetFromJsonAsync<IReadOnlyList<InpatientRow>>(ApiUrl, cancellationToken))!.FirstOrDefault(p => p.AllocationId == allocationId);
        if (row is null) return NotFound();
        if (row.AdmissionId is { } id) return RedirectToAction(nameof(Detail), new { id });
        return View("Admit", new AdmitPage(new PatientPicker(row.PatientId, $"{row.PatientName} ({row.PatientMrn})"), [],
            await GetStaffAsync(client, cancellationToken, UserRoles.Doctor), null, DefaultDoctor(doctorUserId), reason, error,
            allocationId, $"{row.WardName}, bed {row.BedNumber}, since {clock.ToLocal(row.AdmittedAtUtc).ToString(clock.DateTimeFormat)}"));
    }

    private sealed record NewStay(Guid Id);

    private async Task<IActionResult> ToNewStayAsync(HttpResponseMessage response, CancellationToken cancellationToken) =>
        RedirectToAction(nameof(Detail), new { id = (await response.Content.ReadFromJsonAsync<NewStay>(cancellationToken))!.Id });

    // ── One stay ─────────────────────────────────────────────────────────────

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Detail(Guid id, CancellationToken cancellationToken)
    {
        var client = Api();
        if (await GetStayAsync(client, id, cancellationToken) is not { } stay) return NotFound();
        var medication = client.GetFromJsonAsync<IReadOnlyList<MedicationChartRow>>($"{ApiUrl}/{id}/medication", cancellationToken);
        var beds = stay.LeftAtUtc is null ? await client.GetFromJsonAsync<IReadOnlyList<BedResponse>>("/api/beds/free", cancellationToken) : [];
        return View(new StayPage(stay, await medication ?? [], beds ?? []));
    }

    private static async Task<AdmissionResponse?> GetStayAsync(HttpClient client, Guid id, CancellationToken cancellationToken)
    {
        using var response = await client.GetAsync($"{ApiUrl}/{id}", cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound) return null;
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<AdmissionResponse>(cancellationToken);
    }

    [HttpPost("{id:guid}/notes")]
    [RequireSession(UserRoles.Doctor, UserRoles.Nurse)]
    public async Task<IActionResult> AddNote(Guid id, [FromForm] string? text, CancellationToken cancellationToken)
    {
        using var response = await Api().PostAsJsonAsync($"{ApiUrl}/{id}/notes", new AddAdmissionNoteRequest(text ?? ""), cancellationToken);
        if (response.IsSuccessStatusCode) TempData["SuccessMessage"] = "Note saved.";
        else
        {
            TempData["Error"] = await ApiErrorAsync(response, "The note could not be saved.", cancellationToken);
            TempData["Note"] = text?.Length <= 4000 ? text : null; // not lost, so that it can be sent again
        }
        return RedirectToAction(nameof(Detail), new { id });
    }

    [HttpPost("{id:guid}/transfer")]
    public Task<IActionResult> Transfer(Guid id, [FromForm] Guid bedId, [FromForm] string? reason, CancellationToken cancellationToken) =>
        SendAsync(c => c.PostAsJsonAsync($"{ApiUrl}/{id}/transfer", new TransferPatientRequest(bedId, reason), cancellationToken),
            "Patient transferred.", "The patient could not be transferred.", $"/inpatients/{id}", cancellationToken);

    [HttpPost("{id:guid}/left")]
    [RequireSession(UserRoles.Admin, UserRoles.Nurse)]
    public Task<IActionResult> RecordLeft(Guid id, CancellationToken cancellationToken) =>
        SendAsync(c => c.PostAsync($"{ApiUrl}/{id}/left", null, cancellationToken),
            "The patient has left. The bed waits for cleaning.", "This could not be recorded.", $"/inpatients/{id}", cancellationToken);

    // ── Discharge summary ────────────────────────────────────────────────────

    [HttpGet("{id:guid}/discharge")]
    [RequireSession(UserRoles.Doctor)]
    public async Task<IActionResult> Discharge(Guid id, CancellationToken cancellationToken)
    {
        if (await GetStayAsync(Api(), id, cancellationToken) is not { } s) return NotFound();
        if (s.Status != Data.Persistence.Entities.AdmissionStatus.Admitted) return RedirectToAction(nameof(Summary), new { id });
        return View(new DischargePage(s, new DischargeSummaryRequest(
            s.DischargeType, s.FinalDiagnosis, s.HospitalCourse, s.ConditionAtDischarge, s.DischargeMedication, s.FollowUp, s.Version, false)));
    }

    [HttpPost("{id:guid}/discharge")]
    [RequireSession(UserRoles.Doctor)]
    public async Task<IActionResult> Discharge(Guid id, [FromForm] DischargeSummaryRequest form, CancellationToken cancellationToken)
    {
        var client = Api();
        using var response = await client.PutAsJsonAsync($"{ApiUrl}/{id}/summary", form, cancellationToken);
        if (response.IsSuccessStatusCode)
        {
            TempData["SuccessMessage"] = form.Approve ? "Discharge approved. A nurse records when the patient has left." : "Draft saved.";
            return RedirectToAction(form.Approve ? nameof(Detail) : nameof(Discharge), new { id });
        }
        var error = await ApiErrorAsync(response, "The summary could not be saved.", cancellationToken);
        return await GetStayAsync(client, id, cancellationToken) is { } stay ? View(new DischargePage(stay, form, error)) : NotFound();
    }

    [HttpPost("{id:guid}/withdraw-approval")]
    [RequireSession(UserRoles.Doctor)]
    public Task<IActionResult> WithdrawApproval(Guid id, CancellationToken cancellationToken) =>
        SendAsync(c => c.PostAsync($"{ApiUrl}/{id}/withdraw-approval", null, cancellationToken),
            "Approval withdrawn. The summary can be changed again.", "The approval could not be withdrawn.", $"/inpatients/{id}", cancellationToken);

    [HttpGet("{id:guid}/summary")]
    public async Task<IActionResult> Summary(Guid id, CancellationToken cancellationToken) =>
        await GetStayAsync(Api(), id, cancellationToken) is { ApprovedAtUtc: not null } stay ? View(stay) : NotFound();

    [HttpGet("{id:guid}/summary/pdf")]
    public async Task<IActionResult> SummaryPdf(Guid id, CancellationToken cancellationToken) =>
        await GetStayAsync(Api(), id, cancellationToken) is { ApprovedAtUtc: not null } stay
            ? await PdfAsync($"discharge-summary-{stay.PatientMrn}", x => ClinicalDocuments.DischargeSummary(x, stay), cancellationToken) : NotFound();

    // ── Medication ───────────────────────────────────────────────────────────

    [HttpPost("medication/{prescriptionId:guid}/times")]
    [RequireSession(UserRoles.Doctor, UserRoles.Nurse)]
    public Task<IActionResult> SetTimes(Guid prescriptionId, [FromForm] string? times, [FromForm] string? previous, [FromForm] bool stop, [FromForm] string? returnUrl, CancellationToken cancellationToken)
    {
        var list = stop ? [] : (times ?? "").Split([',', ';', ' '], StringSplitOptions.RemoveEmptyEntries);
        if (!stop && list.Length == 0)
        {
            TempData["Error"] = "Enter at least one time, such as 08:00.";
            return Task.FromResult(Return(returnUrl, "/inpatients"));
        }
        return SendAsync(c => c.PutAsJsonAsync($"{ApiUrl}/medication/{prescriptionId}/times", new SetMedicationTimesRequest(list, previous), cancellationToken),
            stop ? "Medication stopped." : "Times saved.", "The times could not be saved.", returnUrl, cancellationToken);
    }

    [HttpPost("medication/{prescriptionId:guid}/doses")]
    [RequireSession(UserRoles.Doctor, UserRoles.Nurse)]
    public Task<IActionResult> RecordDose(Guid prescriptionId, [FromForm] Guid doseId, [FromForm] string? due, [FromForm] string? status,
        [FromForm] DateTime? happenedAt, [FromForm] string? remark, [FromForm] string? returnUrl, CancellationToken cancellationToken)
    {
        DateTime? dueAt = null, happened = null;
        try
        {
            if (!string.IsNullOrEmpty(due)) dueAt = DateTime.Parse(due, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.AdjustToUniversal);
            if (happenedAt is { } typed) happened = clock.ToUtc(typed);
        }
        catch (Exception ex) when (ex is FormatException or ArgumentException)
        {
            TempData["Error"] = ex is ArgumentException ? ex.Message : "This dose could not be found. Look at the chart again.";
            return Task.FromResult(Return(returnUrl, "/inpatients"));
        }
        return SendAsync(c => c.PostAsJsonAsync($"{ApiUrl}/medication/{prescriptionId}/doses",
            new RecordDoseRequest(doseId, dueAt, status ?? "", happened, remark), cancellationToken),
            "Dose recorded.", "The dose could not be recorded.", returnUrl, cancellationToken);
    }

    [HttpPost("medication/doses/{doseId:guid}/void")]
    [RequireSession(UserRoles.Doctor, UserRoles.Nurse)]
    public Task<IActionResult> VoidDose(Guid doseId, [FromForm] string? reason, [FromForm] string? returnUrl, CancellationToken cancellationToken) =>
        SendAsync(c => c.PostAsJsonAsync($"{ApiUrl}/medication/doses/{doseId}/void", new VoidDoseRequest(reason ?? ""), cancellationToken),
            "Marked as wrong. The dose can be recorded again.", "This could not be changed.", returnUrl, cancellationToken);

    private async Task<IActionResult> SendAsync(
        Func<HttpClient, Task<HttpResponseMessage>> send, string done, string failed, string? returnUrl, CancellationToken cancellationToken)
    {
        using var response = await send(Api());
        if (response.IsSuccessStatusCode) TempData["SuccessMessage"] = done;
        else TempData["Error"] = await ApiErrorAsync(response, failed, cancellationToken);
        return Return(returnUrl, "/inpatients");
    }
}
