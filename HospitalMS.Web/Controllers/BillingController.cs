using System.Net;
using HospitalMS.Business.Models;
using HospitalMS.Common.Constants;
using HospitalMS.Data.Persistence.Entities;
using HospitalMS.Web.Documents;
using HospitalMS.Web.Filters;
using HospitalMS.Web.Models;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.Web.Controllers;

[Route("billing")]
[RequireSession]
public sealed class BillingController(IHttpClientFactory f) : AppController(f)
{

    // ── Invoices ─────────────────────────────────────────────────────────────

    [HttpGet("invoices")]
    public async Task<IActionResult> Invoices([FromQuery] ListQuery query, CancellationToken cancellationToken) =>
        View(await GetPageAsync<InvoiceResponse>(Api(), "/api/invoices/search", query, cancellationToken));

    [HttpGet("invoices/{id:guid}")]
    public async Task<IActionResult> InvoiceDetail(Guid id, CancellationToken cancellationToken)
    {
        var client = Api();
        var response = await client.GetAsync($"/api/invoices/{id}", cancellationToken);
        if (!response.IsSuccessStatusCode) return NotFound();
        var invoice = await response.Content.ReadFromJsonAsync<InvoiceResponse>(cancellationToken);
        if (invoice is null) return NotFound();

        var chargeItems = await GetIfAllowedAsync<IReadOnlyList<ChargeItemResponse>>(
            client, "/api/charge-items?activeOnly=true", cancellationToken) ?? [];

        var claimsResponse = await client.GetAsync($"/api/insurance/claims/{id}", cancellationToken);
        IReadOnlyList<InsuranceClaimResponse> claims = [];
        if (claimsResponse.IsSuccessStatusCode)
            claims = await claimsResponse.Content.ReadFromJsonAsync<IReadOnlyList<InsuranceClaimResponse>>(cancellationToken) ?? [];

        // Active policies for this patient, used by the "File claim" form.
        var policiesResponse = await client.GetAsync($"/api/insurance/patient/{invoice.PatientId}", cancellationToken);
        IReadOnlyList<PatientInsuranceResponse> policies = [];
        if (policiesResponse.IsSuccessStatusCode)
        {
            var all = await policiesResponse.Content.ReadFromJsonAsync<IReadOnlyList<PatientInsuranceResponse>>(cancellationToken) ?? [];
            policies = [.. all.Where(p => p.IsActive).OrderByDescending(p => p.IsPrimary)];
        }

        // Null for those who cannot take payments or correct them.
        ViewBag.PaymentMethods = (await GetIfAllowedAsync<FinancePolicy>(client, "/api/finance/rules", cancellationToken))?.PaymentMethods;
        ViewBag.Rates = (await GetIfAllowedAsync<ExchangeRates>(client, "/api/finance/exchange-rates", cancellationToken))?.Latest.Where(r => r.IsToday).ToArray();
        ViewBag.ChargeItems = chargeItems;
        ViewBag.Claims = claims;
        ViewBag.Policies = policies;
        // Claims endpoints are restricted to these roles; a 403 on the lookups above means the same.
        ViewBag.CanManageClaims = claimsResponse.IsSuccessStatusCode;
        ViewData["Title"] = $"Invoice {invoice.InvoiceNumber}";
        ViewData["ActivePage"] = "Billing";
        return View(invoice);
    }

    [HttpGet("invoices/{id:guid}/pdf")]
    public async Task<IActionResult> InvoicePdf(Guid id, CancellationToken cancellationToken)
    {
        var invoice = (await Api().GetFromJsonAsync<InvoiceResponse>($"/api/invoices/{id}", cancellationToken))!;
        return await PdfAsync(invoice.InvoiceNumber, x => BillingDocuments.Invoice(x, invoice), cancellationToken, invoice.Issuer);
    }

    /// <summary>Finished visits without an invoice, and automatic charges that need a decision of the accounts staff.</summary>
    [HttpGet("unbilled")]
    [RequireSession(UserRoles.Admin, UserRoles.AccountsManager)]
    public async Task<IActionResult> Unbilled(CancellationToken cancellationToken)
    {
        var client = Api();
        var visits = client.GetFromJsonAsync<IReadOnlyList<UnbilledVisit>>("/api/visits/unbilled", cancellationToken);
        var charges = client.GetFromJsonAsync<IReadOnlyList<OpenChargeResponse>>("/api/automatic-charges/open", cancellationToken);
        return View(new ToInvoicePage(await visits ?? [], await charges ?? []));
    }

    [HttpPost("charges/{id:guid}/bill")]
    [RequireSession(UserRoles.Admin, UserRoles.AccountsManager)]
    public Task<IActionResult> BillCharge(Guid id, CancellationToken cancellationToken) => DecideChargeAsync(id, "bill", "Added to the draft invoice of the visit.", cancellationToken);

    [HttpPost("charges/{id:guid}/dismiss")]
    [RequireSession(UserRoles.Admin, UserRoles.AccountsManager)]
    public Task<IActionResult> DismissCharge(Guid id, CancellationToken cancellationToken) => DecideChargeAsync(id, "dismiss", "Taken off the list.", cancellationToken);

    private async Task<IActionResult> DecideChargeAsync(Guid id, string action, string done, CancellationToken cancellationToken)
    {
        using var response = await Api().PostAsync($"/api/automatic-charges/open/{id}/{action}", null, cancellationToken);
        if (response.IsSuccessStatusCode) TempData["SuccessMessage"] = done;
        else TempData["Error"] = await ApiErrorAsync(response, "The charge could not be changed.", cancellationToken);
        return RedirectToAction(nameof(Unbilled));
    }

    // ── Automatic charges ────────────────────────────────────────────────────

    [HttpGet("automatic-charges")]
    [RequireSession(UserRoles.Admin, UserRoles.AccountsManager)]
    public async Task<IActionResult> AutomaticCharges([FromQuery] string source = ChargeSource.Consultation, [FromQuery] string? text = null, [FromQuery] int page = 1, CancellationToken cancellationToken = default)
    {
        if (!ChargeSource.All.Contains(source)) return NotFound();
        var client = Api();
        var prices = client.GetFromJsonAsync<PagedResult<AutomaticPriceRow>>(
            $"/api/automatic-charges/prices/{source}{BuildQueryString(("text", text), ("page", page.ToString()))}", cancellationToken);
        var items = client.GetFromJsonAsync<IReadOnlyList<ChargeItemResponse>>("/api/charge-items?activeOnly=true", cancellationToken);
        return View(new AutomaticPricesPage(source, text, (await prices)!, await items ?? []));
    }

    [HttpPost("automatic-charges")]
    [RequireSession(UserRoles.Admin)]
    public async Task<IActionResult> AutomaticCharges([FromForm] string source, [FromForm] string? text, [FromForm] int page,
        [FromForm] List<string> keys, [FromForm] List<string?> codes, [FromForm] List<string?> previous, CancellationToken cancellationToken)
    {
        // Only what was changed on this page, so that two people can work on different prices.
        var changes = keys.Select((key, i) => new AutomaticPriceChange(key, codes.ElementAtOrDefault(i)?.Trim(), previous.ElementAtOrDefault(i)))
            .Where(c => (c.ChargeItemCode ?? "") != (c.Previous ?? "")).ToList();
        if (!ChargeSource.All.Contains(source)) return NotFound();
        if (changes.Count == 0)
        {
            TempData["SuccessMessage"] = "Nothing was changed.";
        }
        else
        {
            using var response = await Api().PutAsJsonAsync($"/api/automatic-charges/prices/{source}", changes, cancellationToken);
            if (response.IsSuccessStatusCode) TempData["SuccessMessage"] = "Prices saved. They count for what is done from now on.";
            else TempData["Error"] = await ApiErrorAsync(response, "The prices could not be saved.", cancellationToken);
        }
        return RedirectToAction(nameof(AutomaticCharges), new { source, text, page });
    }

    [HttpGet("invoices/create")]
    [RequireSession(UserRoles.Admin, UserRoles.AccountsManager, UserRoles.Receptionist)]
    public async Task<IActionResult> CreateInvoice([FromQuery] Guid? patientId, [FromQuery] Guid? encounterId, CancellationToken cancellationToken)
    {
        var client = Api();
        ViewBag.PatientPicker = await GetPatientPickerAsync(client, patientId, cancellationToken);
        ViewBag.PreselectedEncounterId = encounterId;
        ViewData["Title"] = "New Invoice";
        ViewData["ActivePage"] = "Billing";
        return View();
    }

    [HttpPost("invoices/create")]
    [RequireSession(UserRoles.Admin, UserRoles.AccountsManager, UserRoles.Receptionist)]
    public async Task<IActionResult> CreateInvoice(CreateInvoiceRequest request, CancellationToken cancellationToken)
    {
        var client = Api();
        var response = await client.PostAsJsonAsync("/api/invoices", request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            TempData["Error"] = await ApiErrorAsync(response, "Failed to create invoice.", cancellationToken);
            return RedirectToAction(nameof(Invoices));
        }
        var invoice = await response.Content.ReadFromJsonAsync<InvoiceResponse>(cancellationToken);
        TempData["SuccessMessage"] = "Invoice created.";
        return RedirectToAction(nameof(InvoiceDetail), new { id = invoice!.Id });
    }

    [HttpPost("invoices/{id:guid}/line-items")]
    public Task<IActionResult> AddLineItem(Guid id, [FromForm] Guid chargeItemId, [FromForm] int quantity, CancellationToken cancellationToken) =>
        ChangeInvoiceAsync(id, c => c.PostAsJsonAsync($"/api/invoices/{id}/line-items", new AddLineItemRequest(chargeItemId, quantity), cancellationToken), null, "The item could not be added.", cancellationToken);

    [HttpPost("invoices/{id:guid}/line-items/{lineItemId:guid}/remove")]
    public Task<IActionResult> RemoveLineItem(Guid id, Guid lineItemId, CancellationToken cancellationToken) =>
        ChangeInvoiceAsync(id, c => c.DeleteAsync($"/api/invoices/{id}/line-items/{lineItemId}", cancellationToken), null, "The item could not be removed.", cancellationToken);

    [HttpPost("invoices/{id:guid}/issue")]
    public Task<IActionResult> IssueInvoice(Guid id, CancellationToken cancellationToken) =>
        ChangeInvoiceAsync(id, c => c.PatchAsync($"/api/invoices/{id}/issue", null, cancellationToken), "Invoice issued.", "The invoice could not be issued.", cancellationToken);

    [HttpPost("invoices/{id:guid}/void")]
    public Task<IActionResult> VoidInvoice(Guid id, CancellationToken cancellationToken) =>
        ChangeInvoiceAsync(id, c => c.PatchAsync($"/api/invoices/{id}/void", null, cancellationToken), "Invoice voided.", "The invoice could not be voided.", cancellationToken);

    /// <summary>Records a payment as the signed-in user.</summary>
    [HttpPost("invoices/{id:guid}/payments")]
    public Task<IActionResult> RecordPayment(Guid id, [FromForm] decimal amount, [FromForm] string method,
        [FromForm] string? referenceNumber, [FromForm] string? notes, [FromForm] string? currency, CancellationToken cancellationToken)
    {
        // "ZWG 25.4": the currency with the rate that the page showed.
        var parts = (currency ?? "").Split(' ');
        decimal? rate = parts.Length == 2 && decimal.TryParse(parts[1], System.Globalization.NumberStyles.AllowDecimalPoint, System.Globalization.CultureInfo.InvariantCulture, out var shown) ? shown : null;
        return ChangeInvoiceAsync(id, c => c.PostAsJsonAsync($"/api/invoices/{id}/payments",
            new RecordPaymentRequest(id, amount, method, UserId!.Value, referenceNumber, notes, parts[0].Length == 0 ? null : parts[0], rate), cancellationToken),
            "Payment recorded. The receipt is in the list of payments.", "The payment could not be recorded.", cancellationToken);
    }

    private async Task<IActionResult> ChangeInvoiceAsync(
        Guid id, Func<HttpClient, Task<HttpResponseMessage>> send, string? done, string failed, CancellationToken cancellationToken)
    {
        using var response = await send(Api());
        if (!response.IsSuccessStatusCode) TempData["Error"] = await ApiErrorAsync(response, failed, cancellationToken);
        else if (done is not null) TempData["SuccessMessage"] = done;
        return RedirectToAction(nameof(InvoiceDetail), new { id });
    }

    [HttpGet("invoices/{id:guid}/payments/{paymentId:guid}/receipt")]
    public async Task<IActionResult> Receipt(Guid id, Guid paymentId, CancellationToken cancellationToken)
    {
        using var response = await Api().GetAsync($"/api/invoices/{id}/payments/{paymentId}/receipt", cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound) return NotFound();
        response.EnsureSuccessStatusCode();
        return View(await response.Content.ReadFromJsonAsync<PaymentReceipt>(cancellationToken));
    }

    [HttpGet("invoices/{id:guid}/payments/{paymentId:guid}/receipt/pdf")]
    public async Task<IActionResult> ReceiptPdf(Guid id, Guid paymentId, CancellationToken cancellationToken)
    {
        var receipt = (await Api().GetFromJsonAsync<PaymentReceipt>($"/api/invoices/{id}/payments/{paymentId}/receipt", cancellationToken))!;
        return await PdfAsync(receipt.ReceiptNumber, x => BillingDocuments.Receipt(x, receipt), cancellationToken, receipt.Issuer);
    }

    // ── Charge Items ─────────────────────────────────────────────────────────

    [HttpGet("charge-items")]
    public async Task<IActionResult> ChargeItems([FromQuery] ListQuery query, CancellationToken cancellationToken) =>
        View(await GetPageAsync<ChargeItemResponse>(Api(), "/api/charge-items/search", query, cancellationToken));

    [HttpGet("charge-items/create")]
    [RequireSession(UserRoles.Admin)]
    public IActionResult CreateChargeItem()
    {
        ViewData["Title"] = "New Charge Item";
        ViewData["ActivePage"] = "Billing";
        return View();
    }

    [HttpPost("charge-items/create")]
    [RequireSession(UserRoles.Admin)]
    public async Task<IActionResult> CreateChargeItem(CreateChargeItemRequest request, CancellationToken cancellationToken)
    {
        using var response = await Api().PostAsJsonAsync("/api/charge-items", request, cancellationToken);
        if (response.IsSuccessStatusCode)
        {
            TempData["SuccessMessage"] = "Charge item added.";
            return RedirectToAction(nameof(ChargeItems));
        }
        TempData["Error"] = await ApiErrorAsync(response, "The charge item could not be added.", cancellationToken);
        ViewData["Title"] = "New Charge Item";
        ViewData["ActivePage"] = "Billing";
        return View(request);
    }

    [HttpGet("charge-items/{id:guid}/edit")]
    [RequireSession(UserRoles.Admin)]
    public async Task<IActionResult> EditChargeItem(Guid id, CancellationToken cancellationToken)
    {
        using var response = await Api().GetAsync($"/api/charge-items/{id}", cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound) return NotFound();
        response.EnsureSuccessStatusCode();
        return View(await response.Content.ReadFromJsonAsync<ChargeItemResponse>(cancellationToken));
    }

    [HttpPost("charge-items/{id:guid}/edit")]
    [RequireSession(UserRoles.Admin)]
    public async Task<IActionResult> EditChargeItem(Guid id, UpdateChargeItemRequest request, CancellationToken cancellationToken)
    {
        using var response = await Api().PutAsJsonAsync($"/api/charge-items/{id}", request, cancellationToken);
        if (response.IsSuccessStatusCode)
        {
            TempData["SuccessMessage"] = "Charge item saved. Lines already on invoices keep their price.";
            return RedirectToAction(nameof(ChargeItems));
        }
        TempData["Error"] = await ApiErrorAsync(response, "The charge item could not be saved.", cancellationToken);
        return RedirectToAction(nameof(EditChargeItem), new { id });
    }

    [HttpPost("charge-items/{id:guid}/toggle")]
    public async Task<IActionResult> ToggleChargeItem(Guid id, CancellationToken cancellationToken)
    {
        var client = Api();
        await client.PatchAsync($"/api/charge-items/{id}/toggle-active", null, cancellationToken);
        return RedirectToAction(nameof(ChargeItems));
    }

    // ── Helpers ──────────────────────────────────────────────────────────────

    /// <summary>What the insurer lists for the services of an invoice, before anything is claimed.</summary>
    [HttpGet("invoices/{id:guid}/claims/preview")]
    [RequireSession(UserRoles.Admin, UserRoles.AccountsManager)]
    public Task<IActionResult> PreviewClaim(Guid id, [FromQuery] Guid patientInsuranceId, CancellationToken cancellationToken) =>
        ShowClaimAsync($"/api/insurance/claims/preview?invoiceId={id}&patientInsuranceId={patientInsuranceId}", id, cancellationToken);

    [HttpGet("invoices/{id:guid}/claims/{claimId:guid}")]
    [RequireSession(UserRoles.Admin, UserRoles.AccountsManager)]
    public Task<IActionResult> Claim(Guid id, Guid claimId, CancellationToken cancellationToken) =>
        ShowClaimAsync($"/api/insurance/claims/{claimId}/form", id, cancellationToken);

    [HttpGet("invoices/{id:guid}/claims/{claimId:guid}/pdf")]
    [RequireSession(UserRoles.Admin, UserRoles.AccountsManager)]
    public async Task<IActionResult> ClaimPdf(Guid id, Guid claimId, CancellationToken cancellationToken)
    {
        var claim = (await Api().GetFromJsonAsync<ClaimForm>($"/api/insurance/claims/{claimId}/form", cancellationToken))!;
        return claim.InvoiceId != id || claim.ClaimId is null ? NotFound()
            : await PdfAsync($"claim-{claim.ClaimNumber}", x => BillingDocuments.Claim(x, claim), cancellationToken, claim.Issuer);
    }

    private async Task<IActionResult> ShowClaimAsync(string url, Guid invoiceId, CancellationToken cancellationToken)
    {
        using var response = await Api().GetAsync(url, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound) return NotFound();
        if (response.IsSuccessStatusCode && await response.Content.ReadFromJsonAsync<ClaimForm>(cancellationToken) is { } form)
            return form.InvoiceId == invoiceId ? View("Claim", form) : NotFound();
        TempData["Error"] = await ApiErrorAsync(response, "The claim could not be shown.", cancellationToken);
        return RedirectToAction(nameof(InvoiceDetail), new { id = invoiceId });
    }

    [HttpPost("invoices/{id:guid}/claims")]
    public async Task<IActionResult> FileClaim(Guid id, Guid patientInsuranceId, string? claimNumber, CancellationToken cancellationToken)
    {
        if (patientInsuranceId == Guid.Empty || string.IsNullOrWhiteSpace(claimNumber))
        {
            TempData["Error"] = "Choose a policy and enter the insurer's claim number.";
            return RedirectToAction("InvoiceDetail", new { id });
        }

        var client = Api();
        var response = await client.PostAsJsonAsync("/api/insurance/claims",
            new CreateInsuranceClaimRequest(id, patientInsuranceId, claimNumber.Trim()), cancellationToken);

        if (response.IsSuccessStatusCode)
            TempData["SuccessMessage"] = "Claim filed.";
        else
            TempData["Error"] = await ApiErrorAsync(response, "Failed to file claim.", cancellationToken);

        return RedirectToAction("InvoiceDetail", new { id });
    }

    [HttpPost("invoices/{id:guid}/claims/{claimId:guid}/status")]
    public async Task<IActionResult> UpdateClaimStatus(Guid id, Guid claimId, string status,
        decimal? approvedAmount, string? rejectionReason, CancellationToken cancellationToken)
    {
        // Only send the field that matters for the chosen status.
        var amount = status is "Approved" or "Paid" ? approvedAmount : null;
        var reason = status == "Rejected" && !string.IsNullOrWhiteSpace(rejectionReason) ? rejectionReason.Trim() : null;

        var client = Api();
        var response = await client.PatchAsJsonAsync($"/api/insurance/claims/{claimId}/status",
            new UpdateClaimStatusRequest(status, amount, reason), cancellationToken);

        if (response.IsSuccessStatusCode)
            TempData["SuccessMessage"] = $"Claim marked {status.ToLowerInvariant()}.";
        else
            TempData["Error"] = await ApiErrorAsync(response, "Failed to update claim.", cancellationToken);

        return RedirectToAction("InvoiceDetail", new { id });
    }
}
