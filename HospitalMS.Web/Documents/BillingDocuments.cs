using System.Globalization;
using HospitalMS.Business.Models;
using HospitalMS.Common.Money;
using HospitalMS.Data.Persistence.Entities;

namespace HospitalMS.Web.Documents;

/// <summary>Invoices, receipts and claims. The context's issuer is the hospital as it was when they were made.</summary>
internal static class BillingDocuments
{
    public static string Rate(decimal? rate) => rate?.ToString("0.######", CultureInfo.InvariantCulture) ?? "";

    public static Report Invoice(DocumentContext x, InvoiceResponse i)
    {
        var draft = i.Status == InvoiceStatus.Draft;
        var report = new Report(x, draft ? "Draft invoice" : "Tax invoice", i.InvoiceNumber, x.Date(i.CreatedAtUtc));
        if (draft) report.Warning("This is a draft. It has not been issued and may still change.");
        if (i.Status == InvoiceStatus.Voided) report.Warning("This invoice was voided. Nothing is owed on it.");
        report.Facts(("Billed to", i.PatientName), ("MRN", i.PatientMrn), ("Date", x.Date(i.CreatedAtUtc)), ("Due", i.DueDate?.ToString(x.Clock.DateFormat)), ("Status", ViewHelpers.Words(i.Status)))
            .Heading("Services")
            .Table([new("Code", 1.1), new("Description", 3.6), new("Quantity", .9, true), new("Unit price", 1.4, true), new("Total", 1.4, true)],
                i.LineItems.Select(l => new Row(l.ChargeItemCode, l.Description, l.Quantity.ToString("N0"), x.Money(l.UnitPrice), new(x.Money(l.TotalPrice), Bold: true))), empty: "There is nothing on this invoice yet.");

        var amounts = new List<(string, string, bool)> { ("Subtotal", x.Money(i.SubtotalAmount), false) };
        if (i.DiscountAmount != 0) amounts.Add(("Discount", x.Money(-i.DiscountAmount), false));
        if (i.TaxAmount != 0) amounts.Add(("Tax", x.Money(i.TaxAmount), false));
        amounts.Add(("Total", x.Money(i.TotalAmount), true));
        if (i.CreditedAmount != 0) amounts.Add(("Credited", x.Money(-i.CreditedAmount), false));
        amounts.Add(("Paid", x.Money(-i.PaidAmount), false));
        if (i.Status != InvoiceStatus.Voided) amounts.Add((i.BalanceDue < 0 ? "Paid too much" : "Balance due", x.Money(Math.Abs(i.BalanceDue)), true));
        report.Amounts([.. amounts]);

        if (i.Payments.Count > 0)
            report.Heading("Payments").Table([new("Date", 1.6), new("Method", 1.4), new("Reference", 1.6), new("Received by", 1.6), new("Amount", 1.5, true)],
                i.Payments.Select(p => new Row(x.DateAndTime(p.PaidAtUtc), ViewHelpers.Method(p.Method), p.ReferenceNumber ?? "—", p.RecordedByName,
                    new(x.Money(p.Amount), p.CurrencyAmount is { } handed ? $"{HospitalCurrency.Format(handed, p.Currency)} at {Rate(p.ExchangeRate)}" : null, true))));
        if (i.Corrections is { Count: > 0 } corrections)
            report.Heading("Refunds and credit notes").Table([new("Number", 1.4), new("What", 1.2), new("Reason", 2.6), new("Status", 1.1), new("Amount", 1.4, true)],
                corrections.Select(c => new Row(c.Number, ViewHelpers.Words(c.Kind), c.Reason, c.Status, x.Money(c.Amount))));
        return report;
    }

    public static Report Receipt(DocumentContext x, PaymentReceipt r)
    {
        var report = new Report(x, "Payment receipt", r.ReceiptNumber, x.DateAndTime(r.PaidAtUtc));
        if (r.InvoiceVoided) report.Warning("This invoice has been voided since.");
        if (r.TakenBack > 0) report.Warning($"{x.Money(r.TakenBack)} of this payment was refunded or reversed later.");
        report.KeyFigures(new("Received with thanks", x.Money(r.Amount), r.CurrencyAmount is { } handed ? $"Paid as {HospitalCurrency.Format(handed, r.Currency)}, at {Rate(r.ExchangeRate)} for 1 {x.Issuer.Currency}" : null),
                new("Still to be paid", x.Money(r.BalanceAfter), $"on invoice {r.InvoiceNumber}"))
            .Facts(("Received from", r.PatientName), ("MRN", r.PatientMrn), ("For invoice", r.InvoiceNumber), ("Method", ViewHelpers.Method(r.Method)),
                ("Reference", r.ReferenceNumber), ("Received by", r.ReceivedByName))
            .Heading("The invoice after this payment");
        var amounts = new List<(string, string, bool)> { ("Invoice total", x.Money(r.InvoiceTotal), false) };
        if (r.CreditedBefore > 0) amounts.Add(("Credited before", x.Money(-r.CreditedBefore), false));
        amounts.AddRange([("Paid before", x.Money(-r.PaidBefore), false), ("This payment", x.Money(-r.Amount), false), ("Still to be paid", x.Money(r.BalanceAfter), true)]);
        return report.Amounts([.. amounts]);
    }

    /// <summary>For the medical aid. What its tariff would pay is for the hospital only, so it is not on it.</summary>
    public static Report Claim(DocumentContext x, ClaimForm c)
    {
        var report = new Report(x, "Medical aid claim", c.ClaimNumber!, x.Date(c.SubmittedAtUtc!.Value))
            .Heading("Member")
            .Facts(("Medical aid", c.ProviderName), ("Plan", c.Plan), ("Member number", c.PolicyNumber), ("Group", c.GroupNumber))
            .Heading("Patient and treatment")
            .Facts(("Patient", c.PatientName), ("MRN", c.PatientMrn), ("Born", c.DateOfBirth?.ToString(x.Clock.DateFormat)), ("Doctor", c.DoctorName),
                ("Invoice", c.InvoiceNumber), ("Invoice date", x.Date(c.InvoiceDateUtc)))
            .Heading("Services");
        return c.Lines.Count == 0
            ? report.Text("This claim was filed before the services of a claim were recorded.")
            : report.Table([new("Tariff code", 1.2), new("Service", 4), new("Quantity", .9, true), new("Charged", 1.4, true)],
                    c.Lines.Select(l => new Row(l.TariffCode ?? "—", l.Description, l.Quantity.ToString("N0"), x.Money(l.Charged))))
                .Amounts(("Total claimed", x.Money(c.Charged), true));
    }
}
