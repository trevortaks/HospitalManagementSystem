using System.Globalization;
using System.Net;
using System.Text.Json;
using HospitalMS.Business.Models;
using HospitalMS.Common.Constants;
using HospitalMS.Common.Time;
using HospitalMS.Data.Persistence.Entities;
using HospitalMS.Web.Documents;
using HospitalMS.Web.Filters;
using HospitalMS.Web.Models;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.Web.Controllers;

/// <summary>Refunds, credit notes, cashier shifts and the reports about them. The API decides who may do what.</summary>
[Route("finance")]
[RequireSession(UserRoles.Admin, UserRoles.AccountsManager)]
public sealed class FinanceController(IHttpClientFactory f, HospitalClock clock) : AppController(f)
{
    private static string Amount(decimal amount) => amount.ToString("0.00", CultureInfo.InvariantCulture);

    private async Task<ListPage<T>> ListAsync<T>(string url, ListQuery query, CancellationToken ct) =>
        new((await Api().GetFromJsonAsync<PagedResult<T>>(url + BuildQueryString(("status", query.Status), ("page", query.Page.ToString())), ct))!, query);

    private static async Task<T?> FindAsync<T>(HttpClient client, string url, CancellationToken ct) where T : class
    {
        using var response = await client.GetAsync(url, ct);
        if (response.StatusCode == HttpStatusCode.NotFound) return null;
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<T>(ct);
    }

    /// <summary>Sends a decision and goes back to the page it was made on, with what came of it.</summary>
    private async Task<IActionResult> DecideAsync(string url, object body, string done, string page, Guid id, CancellationToken ct)
    {
        using var response = await Api().PostAsJsonAsync(url, body, ct);
        if (response.IsSuccessStatusCode) TempData["SuccessMessage"] = done;
        else TempData["Error"] = await MessageAsync(response, ct);
        return RedirectToAction(page, new { id });
    }

    /// <summary>As <see cref="AppController.ApiErrorAsync"/>, but these refusals say who may do it instead.</summary>
    private static async Task<string> MessageAsync(HttpResponseMessage response, CancellationToken ct)
    {
        if (response.StatusCode == HttpStatusCode.Forbidden && response.Content.Headers.ContentType?.MediaType == "application/json"
            && await response.Content.ReadFromJsonAsync<JsonElement>(ct) is { ValueKind: JsonValueKind.Object } body && body.TryGetProperty("message", out var message))
            return message.GetString()!;
        return await ApiErrorAsync(response, "This could not be saved. Please try again.", ct);
    }

    // ── Refunds and reversals ────────────────────────────────────────────────

    [HttpGet("refunds")]
    public async Task<IActionResult> Refunds([FromQuery] ListQuery query, CancellationToken ct) => View(await ListAsync<RefundResponse>("/api/finance/refunds", query, ct));

    /// <summary>Only of what counts: one that was asked for or declined is not a receipt.</summary>
    [HttpGet("refunds/{id:guid}/pdf")]
    public async Task<IActionResult> RefundPdf(Guid id, CancellationToken ct) =>
        await FindAsync<RefundResponse>(Api(), $"/api/finance/refunds/{id}", ct) is { Status: RefundStatus.Approved or RefundStatus.Returned } refund
            ? await PdfAsync(refund.Number, x => FinanceDocuments.Refund(x, refund), ct, refund.Issuer) : NotFound();

    [HttpGet("refunds/{id:guid}")]
    public async Task<IActionResult> Refund(Guid id, CancellationToken ct)
    {
        var client = Api();
        if (await FindAsync<RefundResponse>(client, $"/api/finance/refunds/{id}", ct) is not { } refund) return NotFound();
        var rules = await client.GetFromJsonAsync<FinancePolicy>("/api/finance/rules", ct);
        return View(new RefundPage(refund, rules!.PaymentMethods));
    }

    [HttpGet("refunds/new")]
    public Task<IActionResult> NewRefund(Guid invoiceId, Guid paymentId, string? kind, CancellationToken ct) =>
        ShowRefundFormAsync(invoiceId, new RequestRefundRequest(Guid.NewGuid(), paymentId, kind == RefundKind.Reversal ? RefundKind.Reversal : RefundKind.Refund, 0, null), null, ct);

    private async Task<IActionResult> ShowRefundFormAsync(Guid invoiceId, RequestRefundRequest entry, string? error, CancellationToken ct)
    {
        if (await FindAsync<InvoiceResponse>(Api(), $"/api/invoices/{invoiceId}", ct) is not { } invoice
            || invoice.Payments.FirstOrDefault(p => p.Id == entry.PaymentId) is not { } payment) return NotFound();
        var asked = invoice.Corrections?.Where(c => c.PaymentId == payment.Id && c.Status == RefundStatus.Requested).Sum(c => c.Amount) ?? 0;
        var left = payment.Amount - payment.TakenBack - asked;
        return View("NewRefund", new RefundForm(entry.Amount == 0 ? entry with { Amount = left } : entry, invoice, payment, left, error));
    }

    [HttpPost("refunds/new")]
    public async Task<IActionResult> NewRefund([FromForm] Guid invoiceId, [FromForm] RequestRefundRequest entry, CancellationToken ct)
    {
        if (!ModelState.IsValid) return await ShowRefundFormAsync(invoiceId, entry, "Enter the amount as a number, for example 12.50.", ct);
        using var response = await Api().PostAsJsonAsync("/api/finance/refunds", entry, ct);
        if (!response.IsSuccessStatusCode) return await ShowRefundFormAsync(invoiceId, entry, await MessageAsync(response, ct), ct);
        TempData["SuccessMessage"] = "Asked for. The invoice changes when it is approved.";
        return RedirectToAction(nameof(Refund), new { id = entry.Id });
    }

    [HttpPost("refunds/{id:guid}/approve")]
    public Task<IActionResult> ApproveRefund(Guid id, string? note, CancellationToken ct) =>
        DecideAsync($"/api/finance/refunds/{id}/approve", new DecisionRequest(note), "Approved. The balance of the invoice is changed.", nameof(Refund), id, ct);

    [HttpPost("refunds/{id:guid}/decline")]
    public Task<IActionResult> DeclineRefund(Guid id, string? note, CancellationToken ct) =>
        DecideAsync($"/api/finance/refunds/{id}/decline", new DecisionRequest(note), "Declined.", nameof(Refund), id, ct);

    [HttpPost("refunds/{id:guid}/withdraw")]
    public Task<IActionResult> WithdrawRefund(Guid id, CancellationToken ct) =>
        DecideAsync($"/api/finance/refunds/{id}/withdraw", new { }, "Withdrawn.", nameof(Refund), id, ct);

    [HttpPost("refunds/{id:guid}/close")]
    public Task<IActionResult> CloseRefund(Guid id, [FromForm] CloseRefundRequest entry, CancellationToken ct) =>
        DecideAsync($"/api/finance/refunds/{id}/close", entry, entry.Failed ? "The payment counts again." : "Recorded that the money went back.", nameof(Refund), id, ct);

    // ── Credit notes ─────────────────────────────────────────────────────────

    [HttpGet("credit-notes")]
    public async Task<IActionResult> CreditNotes([FromQuery] ListQuery query, CancellationToken ct) => View(await ListAsync<CreditNoteResponse>("/api/finance/credit-notes", query, ct));

    [HttpGet("credit-notes/{id:guid}")]
    public async Task<IActionResult> CreditNote(Guid id, CancellationToken ct) =>
        await FindAsync<CreditNoteResponse>(Api(), $"/api/finance/credit-notes/{id}", ct) is { } note ? View(note) : NotFound();

    [HttpGet("credit-notes/{id:guid}/pdf")]
    public async Task<IActionResult> CreditNotePdf(Guid id, CancellationToken ct) =>
        await FindAsync<CreditNoteResponse>(Api(), $"/api/finance/credit-notes/{id}", ct) is { Status: CreditNoteStatus.Approved } note
            ? await PdfAsync(note.Number, x => FinanceDocuments.CreditNote(x, note), ct, note.Issuer) : NotFound();

    [HttpGet("credit-notes/new")]
    public Task<IActionResult> NewCreditNote(Guid invoiceId, CancellationToken ct) =>
        ShowCreditFormAsync(invoiceId, Guid.NewGuid(), null, null, new Dictionary<Guid, string?>(), null, ct);

    private async Task<IActionResult> ShowCreditFormAsync(
        Guid invoiceId, Guid id, string? cause, string? reason, IReadOnlyDictionary<Guid, string?> amounts, string? error, CancellationToken ct)
    {
        using var response = await Api().GetAsync($"/api/finance/invoices/{invoiceId}/creditable", ct);
        if (response.StatusCode == HttpStatusCode.NotFound) return NotFound();
        if (!response.IsSuccessStatusCode)
        {
            TempData["Error"] = await MessageAsync(response, ct);
            return RedirectToAction("InvoiceDetail", "Billing", new { id = invoiceId });
        }
        return View("NewCreditNote", new CreditNoteForm(id, (await response.Content.ReadFromJsonAsync<CreditableInvoice>(ct))!, cause, reason, amounts, error));
    }

    [HttpPost("credit-notes/new")]
    public async Task<IActionResult> NewCreditNote([FromForm] Guid invoiceId, [FromForm] Guid id, [FromForm] string? cause, [FromForm] string? reason,
        [FromForm] List<Guid> lineIds, [FromForm] List<string?> amounts, CancellationToken ct)
    {
        var typed = lineIds.Zip(amounts).DistinctBy(l => l.First).ToDictionary(l => l.First, l => l.Second?.Trim());
        var lines = new List<CreditLineRequest>();
        foreach (var (line, text) in typed.Where(t => !string.IsNullOrEmpty(t.Value)))
        {
            if (!decimal.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var amount))
                return await ShowCreditFormAsync(invoiceId, id, cause, reason, typed, "Enter amounts as numbers, for example 12.50.", ct);
            if (amount != 0) lines.Add(new(line, amount));
        }
        using var response = await Api().PostAsJsonAsync("/api/finance/credit-notes", new RequestCreditNoteRequest(id, invoiceId, cause ?? "", reason, lines), ct);
        if (!response.IsSuccessStatusCode) return await ShowCreditFormAsync(invoiceId, id, cause, reason, typed, await MessageAsync(response, ct), ct);
        TempData["SuccessMessage"] = "Asked for. The invoice changes when it is approved.";
        return RedirectToAction(nameof(CreditNote), new { id });
    }

    [HttpPost("credit-notes/{id:guid}/approve")]
    public Task<IActionResult> ApproveCreditNote(Guid id, string? note, CancellationToken ct) =>
        DecideAsync($"/api/finance/credit-notes/{id}/approve", new DecisionRequest(note), "Approved. The balance of the invoice is changed.", nameof(CreditNote), id, ct);

    [HttpPost("credit-notes/{id:guid}/decline")]
    public Task<IActionResult> DeclineCreditNote(Guid id, string? note, CancellationToken ct) =>
        DecideAsync($"/api/finance/credit-notes/{id}/decline", new DecisionRequest(note), "Declined.", nameof(CreditNote), id, ct);

    [HttpPost("credit-notes/{id:guid}/withdraw")]
    public Task<IActionResult> WithdrawCreditNote(Guid id, CancellationToken ct) =>
        DecideAsync($"/api/finance/credit-notes/{id}/withdraw", new { }, "Withdrawn.", nameof(CreditNote), id, ct);

    // ── Cashier ──────────────────────────────────────────────────────────────

    [HttpGet("cashier")]
    public Task<IActionResult> Cashier(CancellationToken ct) => ShowCashierAsync(null, null, null, null, ct);

    private async Task<IActionResult> ShowCashierAsync(string? counted, Dictionary<string, decimal>? other, string? explanation, string? error, CancellationToken ct)
    {
        var client = Api();
        var rates = (await client.GetFromJsonAsync<ExchangeRates>("/api/finance/exchange-rates", ct))!;
        using var response = await client.GetAsync("/api/finance/shifts/current", ct);
        response.EnsureSuccessStatusCode();
        var shift = response.StatusCode == HttpStatusCode.NoContent ? null : await response.Content.ReadFromJsonAsync<ShiftReport>(ct);
        IReadOnlyList<string> currencies = [.. rates.Latest.Select(r => r.Currency).Union(shift?.Shift.Other.Select(o => o.Currency) ?? []).Order(StringComparer.Ordinal)];
        return View("Cashier", new CashierPage(shift, currencies, counted, explanation, error, other));
    }

    [HttpPost("cashier/open")]
    public async Task<IActionResult> OpenShift([FromForm] OpenShiftRequest entry, CancellationToken ct)
    {
        if (!ModelState.IsValid) return await ShowCashierAsync(null, null, null, "Enter the cash in the drawer as a number.", ct);
        using var response = await Api().PostAsJsonAsync("/api/finance/shifts/open", entry, ct);
        if (!response.IsSuccessStatusCode) return await ShowCashierAsync(null, null, null, await MessageAsync(response, ct), ct);
        TempData["SuccessMessage"] = "Your shift is open. Payments that you record now belong to it.";
        return RedirectToAction(nameof(Cashier));
    }

    [HttpPost("cashier/close")]
    public async Task<IActionResult> CloseShift([FromForm] CloseShiftRequest entry, CancellationToken ct)
    {
        if (!ModelState.IsValid) return await ShowCashierAsync(null, entry.Other, entry.Explanation, "Enter the counted cash as a number.", ct);
        using var response = await Api().PostAsJsonAsync("/api/finance/shifts/close", entry, ct);
        if (!response.IsSuccessStatusCode) return await ShowCashierAsync(Amount(entry.CountedCash), entry.Other, entry.Explanation, await MessageAsync(response, ct), ct);
        TempData["SuccessMessage"] = "The shift is closed. This is its report.";
        return RedirectToAction(nameof(Shift), new { id = entry.ShiftId });
    }

    [HttpGet("shifts")]
    public async Task<IActionResult> Shifts([FromQuery] ListQuery query, CancellationToken ct) => View(await ListAsync<ShiftSummary>("/api/finance/shifts", query, ct));

    [HttpGet("shifts/{id:guid}")]
    public async Task<IActionResult> Shift(Guid id, CancellationToken ct) =>
        await FindAsync<ShiftReport>(Api(), $"/api/finance/shifts/{id}", ct) is { } shift ? View(shift) : NotFound();

    [HttpGet("shifts/{id:guid}/pdf")]
    public async Task<IActionResult> ShiftPdf(Guid id, CancellationToken ct) =>
        await FindAsync<ShiftReport>(Api(), $"/api/finance/shifts/{id}", ct) is { } shift
            ? await PdfAsync($"cashier-report-{clock.LocalDate(shift.Shift.OpenedAtUtc):yyyy-MM-dd}", x => FinanceDocuments.Shift(x, shift), ct) : NotFound();

    [HttpPost("shifts/{id:guid}/review")]
    public Task<IActionResult> ReviewShift(Guid id, string? note, CancellationToken ct) =>
        DecideAsync($"/api/finance/shifts/{id}/review", new DecisionRequest(note), "The shift is reviewed.", nameof(Shift), id, ct);

    // ── Exchange rates ───────────────────────────────────────────────────────

    [HttpGet("exchange-rates")]
    public Task<IActionResult> ExchangeRates(CancellationToken ct) => ShowRatesAsync(null, null, null, ct);

    private async Task<IActionResult> ShowRatesAsync(string? currency, string? rate, string? error, CancellationToken ct) =>
        View("ExchangeRates", new ExchangeRatesPage((await Api().GetFromJsonAsync<ExchangeRates>("/api/finance/exchange-rates", ct))!, currency, rate, error));

    [HttpPost("exchange-rates")]
    public async Task<IActionResult> ExchangeRates([FromForm] SetExchangeRateRequest entry, CancellationToken ct)
    {
        if (!ModelState.IsValid) return await ShowRatesAsync(entry.Currency, null, "Enter the rate as a number, for example 25.40.", ct);
        using var response = await Api().PostAsJsonAsync("/api/finance/exchange-rates", entry, ct);
        if (!response.IsSuccessStatusCode)
            return await ShowRatesAsync(entry.Currency, entry.Rate.ToString("0.######", CultureInfo.InvariantCulture), await MessageAsync(response, ct), ct);
        TempData["SuccessMessage"] = "The rate is saved. It counts from now on.";
        return RedirectToAction(nameof(ExchangeRates));
    }

    // ── Reports ──────────────────────────────────────────────────────────────

    [HttpGet("reports")]
    public async Task<IActionResult> Reports(string? name, DateOnly? from, DateOnly? to, CancellationToken ct) =>
        await GetReportAsync(name, from, to, ct) is { } page ? View(page) : NotFound();

    [HttpGet("reports/pdf")]
    public async Task<IActionResult> ReportPdf(string? name, DateOnly? from, DateOnly? to, CancellationToken ct)
    {
        if (await GetReportAsync(name, from, to, ct) is not { } page) return NotFound();
        if (page.Data is null) return RedirectToAction(nameof(Reports), new { name, from = from?.ToString("yyyy-MM-dd"), to = to?.ToString("yyyy-MM-dd") }); // says what is wrong
        var days = page.Data is BalancesReport today ? $"{today.Day:yyyy-MM-dd}" : $"{page.From:yyyy-MM-dd}_{page.To:yyyy-MM-dd}";
        return await PdfAsync($"{page.Name}-{days}", x => FinanceDocuments.For(x, page), ct);
    }

    /// <summary>Null when there is no such report.</summary>
    private async Task<FinanceReportPage?> GetReportAsync(string? name, DateOnly? from, DateOnly? to, CancellationToken ct)
    {
        name ??= FinanceReportPage.All[0].Name;
        if (FinanceReportPage.All.All(r => r.Name != name)) return null;
        var last = to ?? clock.Today;
        var first = from ?? new DateOnly(last.Year, last.Month, 1);
        var client = Api();
        var differences = await client.GetFromJsonAsync<IReadOnlyList<LedgerDifference>>("/api/finance/reports/check", ct) ?? [];
        using var response = await client.GetAsync($"/api/finance/reports/{name}{BuildQueryString(("from", first.ToString("yyyy-MM-dd")), ("to", last.ToString("yyyy-MM-dd")))}", ct);
        var page = new FinanceReportPage(name, first, last, null, differences);
        if (response.StatusCode == HttpStatusCode.BadRequest) return page with { Error = await MessageAsync(response, ct) };
        response.EnsureSuccessStatusCode();
        return page with
        {
            Data = name switch
            {
                "collections" => await response.Content.ReadFromJsonAsync<CollectionsReport>(ct),
                "revenue" => await response.Content.ReadFromJsonAsync<RevenueBreakdown>(ct),
                "balances" => await response.Content.ReadFromJsonAsync<BalancesReport>(ct),
                "corrections" => await response.Content.ReadFromJsonAsync<CorrectionsReport>(ct),
                _ => (object?)await response.Content.ReadFromJsonAsync<ShiftsReport>(ct)
            }
        };
    }

    // ── Rules ────────────────────────────────────────────────────────────────

    [HttpGet("rules")]
    [RequireSession(UserRoles.Admin)]
    public async Task<IActionResult> Rules(CancellationToken ct)
    {
        var rules = (await Api().GetFromJsonAsync<FinancePolicy>("/api/finance/rules", ct))!;
        return View(new FinanceRulesPage(FinanceRulesForm.From(rules), JsonSerializer.Serialize(rules)));
    }

    [HttpPost("rules")]
    [RequireSession(UserRoles.Admin)]
    public async Task<IActionResult> Rules([FromForm] FinanceRulesForm form, [FromForm] string previous, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View(new FinanceRulesPage(form, previous, "Enter the limit as a number, for example 100.00."));
        FinancePolicy? shown = null;
        try { shown = JsonSerializer.Deserialize<FinancePolicy>(previous); }
        catch (JsonException) { }
        if (shown?.DebtDays is null || shown.PaymentMethods is null) return RedirectToAction(nameof(Rules));
        using var response = await Api().PutAsJsonAsync("/api/finance/rules", new UpdateFinancePolicyRequest(form.ToPolicy(), shown), ct);
        if (!response.IsSuccessStatusCode) return View(new FinanceRulesPage(form, previous, await MessageAsync(response, ct)));
        TempData["SuccessMessage"] = "The rules for money are saved.";
        return RedirectToAction(nameof(Rules));
    }
}
