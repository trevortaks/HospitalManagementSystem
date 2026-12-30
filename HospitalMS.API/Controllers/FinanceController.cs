using HospitalMS.API.Infrastructure;
using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Constants;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.API.Controllers;

/// <summary>
/// Corrections of payments and invoices, cashier shifts and the reports about them. Who may approve what depends on the
/// hospital's settings, which the services check. Everything is done as the signed-in user.
/// </summary>
[ApiController]
[Route("api/finance")]
[RoleBasedAuth(UserRoles.Admin, UserRoles.AccountsManager)]
[RuleErrors]
public sealed class FinanceController(
    IRefundService refunds, ICreditNoteService credits, ICashierService cashier, IFinancialReportService reports, IHospitalSettingsService settings,
    IExchangeRateService rates) : ControllerBase
{
    [HttpGet("rules")]
    public async Task<IActionResult> GetRules(CancellationToken ct) => Ok(await settings.GetFinancePolicyAsync(ct));

    [HttpPut("rules")]
    [RoleBasedAuth(UserRoles.Admin)]
    public async Task<IActionResult> SetRules([FromBody] UpdateFinancePolicyRequest request, CancellationToken ct) => Ok(await settings.SetFinancePolicyAsync(request, ct));

    // ── Exchange rates ───────────────────────────────────────────────────────

    [HttpGet("exchange-rates")]
    public async Task<IActionResult> GetExchangeRates(CancellationToken ct) => Ok(await rates.GetAsync(ct));

    [HttpPost("exchange-rates")]
    public async Task<IActionResult> SetExchangeRate([FromBody] SetExchangeRateRequest request, CancellationToken ct) => Ok(await rates.SetAsync(request, ct));

    // ── Refunds and reversals ────────────────────────────────────────────────

    [HttpGet("refunds")]
    public async Task<IActionResult> GetRefunds(string? status, DateOnly? from, DateOnly? to, int page = 1, CancellationToken ct = default) =>
        Ok(await refunds.SearchAsync(status, from, to, page, ct));

    [HttpGet("refunds/{id:guid}")]
    public async Task<IActionResult> GetRefund(Guid id, CancellationToken ct) => await refunds.GetAsync(id, ct) is { } refund ? Ok(refund) : NotFound();

    [HttpPost("refunds")]
    public async Task<IActionResult> RequestRefund([FromBody] RequestRefundRequest request, CancellationToken ct) => Ok(await refunds.RequestAsync(request, ct));

    [HttpPost("refunds/{id:guid}/approve")]
    public async Task<IActionResult> ApproveRefund(Guid id, [FromBody] DecisionRequest request, CancellationToken ct) => Ok(await refunds.ApproveAsync(id, request.Note, ct));

    [HttpPost("refunds/{id:guid}/decline")]
    public async Task<IActionResult> DeclineRefund(Guid id, [FromBody] DecisionRequest request, CancellationToken ct) => Ok(await refunds.DeclineAsync(id, request.Note, ct));

    [HttpPost("refunds/{id:guid}/withdraw")]
    public async Task<IActionResult> WithdrawRefund(Guid id, CancellationToken ct) => Ok(await refunds.WithdrawAsync(id, ct));

    /// <summary>Records that the money went back, or could not. This never moves money itself.</summary>
    [HttpPost("refunds/{id:guid}/close")]
    public async Task<IActionResult> CloseRefund(Guid id, [FromBody] CloseRefundRequest request, CancellationToken ct) => Ok(await refunds.CloseAsync(id, request, ct));

    // ── Credit notes ─────────────────────────────────────────────────────────

    [HttpGet("credit-notes")]
    public async Task<IActionResult> GetCreditNotes(string? status, DateOnly? from, DateOnly? to, int page = 1, CancellationToken ct = default) =>
        Ok(await credits.SearchAsync(status, from, to, page, ct));

    [HttpGet("credit-notes/{id:guid}")]
    public async Task<IActionResult> GetCreditNote(Guid id, CancellationToken ct) => await credits.GetAsync(id, ct) is { } note ? Ok(note) : NotFound();

    [HttpGet("invoices/{id:guid}/creditable")]
    public async Task<IActionResult> GetCreditable(Guid id, CancellationToken ct) => await credits.GetCreditableAsync(id, ct) is { } invoice ? Ok(invoice) : NotFound();

    [HttpPost("credit-notes")]
    public async Task<IActionResult> RequestCreditNote([FromBody] RequestCreditNoteRequest request, CancellationToken ct) => Ok(await credits.RequestAsync(request, ct));

    [HttpPost("credit-notes/{id:guid}/approve")]
    public async Task<IActionResult> ApproveCreditNote(Guid id, [FromBody] DecisionRequest request, CancellationToken ct) => Ok(await credits.ApproveAsync(id, request.Note, ct));

    [HttpPost("credit-notes/{id:guid}/decline")]
    public async Task<IActionResult> DeclineCreditNote(Guid id, [FromBody] DecisionRequest request, CancellationToken ct) => Ok(await credits.DeclineAsync(id, request.Note, ct));

    [HttpPost("credit-notes/{id:guid}/withdraw")]
    public async Task<IActionResult> WithdrawCreditNote(Guid id, CancellationToken ct) => Ok(await credits.WithdrawAsync(id, ct));

    // ── Cashier ──────────────────────────────────────────────────────────────

    /// <summary>204 when the signed-in user has no open shift.</summary>
    [HttpGet("shifts/current")]
    public async Task<IActionResult> GetCurrentShift(CancellationToken ct) => await cashier.GetCurrentAsync(ct) is { } shift ? Ok(shift) : NoContent();

    [HttpGet("shifts")]
    public async Task<IActionResult> GetShifts(string? status, DateOnly? from, DateOnly? to, int page = 1, CancellationToken ct = default) =>
        Ok(await cashier.SearchAsync(status, from, to, page, ct));

    [HttpGet("shifts/{id:guid}")]
    public async Task<IActionResult> GetShift(Guid id, CancellationToken ct) => await cashier.GetAsync(id, ct) is { } shift ? Ok(shift) : NotFound();

    [HttpPost("shifts/open")]
    public async Task<IActionResult> OpenShift([FromBody] OpenShiftRequest request, CancellationToken ct) => Ok(await cashier.OpenAsync(request, ct));

    [HttpPost("shifts/close")]
    public async Task<IActionResult> CloseShift([FromBody] CloseShiftRequest request, CancellationToken ct) => Ok(await cashier.CloseAsync(request, ct));

    [HttpPost("shifts/{id:guid}/review")]
    public async Task<IActionResult> ReviewShift(Guid id, [FromBody] DecisionRequest request, CancellationToken ct) => Ok(await cashier.ReviewAsync(id, request.Note, ct));

    // ── Reports ──────────────────────────────────────────────────────────────

    [HttpGet("reports/collections")]
    public async Task<IActionResult> GetCollections([FromQuery] PeriodQuery period, CancellationToken ct) => Ok(await reports.GetCollectionsAsync(period, ct));

    [HttpGet("reports/revenue")]
    public async Task<IActionResult> GetRevenue([FromQuery] PeriodQuery period, CancellationToken ct) => Ok(await reports.GetRevenueAsync(period, ct));

    [HttpGet("reports/corrections")]
    public async Task<IActionResult> GetCorrections([FromQuery] PeriodQuery period, CancellationToken ct) => Ok(await reports.GetCorrectionsAsync(period, ct));

    [HttpGet("reports/shifts")]
    public async Task<IActionResult> GetShiftsReport([FromQuery] PeriodQuery period, CancellationToken ct) => Ok(await cashier.GetReportAsync(period, ct));

    [HttpGet("reports/balances")]
    public async Task<IActionResult> GetBalances(CancellationToken ct) => Ok(await reports.GetBalancesAsync(ct));

    [HttpGet("reports/check")]
    public async Task<IActionResult> Check(CancellationToken ct) => Ok(await reports.CheckAsync(ct));
}
