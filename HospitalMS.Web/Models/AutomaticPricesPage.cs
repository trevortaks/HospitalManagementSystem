using HospitalMS.Business.Models;

namespace HospitalMS.Web.Models;

public sealed record AutomaticPricesPage(string Source, string? Text, PagedResult<AutomaticPriceRow> Prices, IReadOnlyList<ChargeItemResponse> ChargeItems);

/// <summary>What accounts still have to do: finished visits without an invoice, and charges that need a decision.</summary>
public sealed record ToInvoicePage(IReadOnlyList<UnbilledVisit> Visits, IReadOnlyList<OpenChargeResponse> Charges);
