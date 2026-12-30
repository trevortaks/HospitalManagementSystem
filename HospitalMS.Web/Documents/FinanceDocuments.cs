using HospitalMS.Business.Models;
using HospitalMS.Common.Money;
using HospitalMS.Data.Persistence.Entities;
using HospitalMS.Web.Models;

namespace HospitalMS.Web.Documents;

/// <summary>The financial reports and the papers of refunds, credit notes and cashier shifts.</summary>
internal static class FinanceDocuments
{
    private const int MostBars = 10;

    /// <summary>The report that a page shows, whole: the page stops after the first hundred patients, the document does not.</summary>
    public static Report For(DocumentContext context, FinanceReportPage page)
    {
        var wide = page.Data is BalancesReport or ShiftsReport;
        var report = new Report(context, page.Title,
            page.Data is BalancesReport today ? $"As of {context.Day(today.Day)}" : page.From == page.To ? context.Day(page.From) : $"{context.Day(page.From)} – {context.Day(page.To)}",
            context.Issuer.Currency is { } currency ? $"Amounts in {currency} unless stated otherwise" : null, wide);
        if (page.Differences.Count > 0)
            report.Warning($"The totals of {Count(page.Differences.Count, "invoice")} do not agree with their records. Have this looked into before you rely on this report. "
                + string.Join(", ", page.Differences.Take(10).Select(d => d.InvoiceNumber)) + (page.Differences.Count > 10 ? " and others" : ""));
        return page.Data switch
        {
            CollectionsReport c => Collections(report, context, c),
            RevenueBreakdown r => Revenue(report, context, r),
            BalancesReport b => Balances(report, context, b),
            CorrectionsReport k => Corrections(report, context, k),
            ShiftsReport s => Shifts(report, context, s),
            _ => throw new ArgumentException($"There is no document for {page.Name}.")
        };
    }

    private static Report Collections(Report report, DocumentContext x, CollectionsReport c)
    {
        var net = c.Methods.Sum(m => m.Net);
        report.KeyFigures(
                new("Received", x.Money(c.Methods.Sum(m => m.Received))), new("Refunded", x.Money(c.Methods.Sum(m => m.Refunded))),
                new("Reversed", x.Money(c.Methods.Sum(m => m.Reversed))), new("Net collections", x.Money(net), Tone: net < 0 ? Tone.Bad : Tone.Plain))
            .Note("Payments count on the day they were recorded; refunds and reversals on the day they were approved, under the method of the payment.");

        var unit = x.Issuer.Currency is { } currency ? $", in {currency}" : "";
        var days = c.To.DayNumber - c.From.DayNumber + 1;
        if (days is > 1 and <= 31)
        {
            var byDay = c.Days.ToDictionary(d => d.Day, d => d.Methods.Sum(m => m.Net));
            report.Heading("Net collections by day").Columns(
                [.. Enumerable.Range(0, days).Select(c.From.AddDays).Select(d => Bar(d.ToString("d MMM"), byDay.GetValueOrDefault(d)))], $"Net per day{unit}", x.Money);
        }
        else if (days > 31)
        {
            var byMonth = c.Days.GroupBy(d => new DateOnly(d.Day.Year, d.Day.Month, 1)).ToDictionary(g => g.Key, g => g.Sum(d => d.Methods.Sum(m => m.Net)));
            var first = new DateOnly(c.From.Year, c.From.Month, 1);
            var months = (c.To.Year - first.Year) * 12 + c.To.Month - first.Month + 1;
            if (months is > 1 and <= 31)
                report.Heading("Net collections by month").Columns(
                    [.. Enumerable.Range(0, months).Select(first.AddMonths).Select(m => Bar(m.ToString("MMM yy"), byMonth.GetValueOrDefault(m)))], $"Net per month{unit}", x.Money);
        }

        report.Heading("By payment method").Table(MethodColumns("Method"), c.Methods.Select(m => Method(m, x.Money)), MethodTotal(c.Methods, x.Money));
        if (c.OtherCurrencies.Count > 0)
            report.Heading("Of this, in other currencies").Table(MethodColumns("Method"), c.OtherCurrencies.Select(o => Method(o.Totals, a => HospitalCurrency.Format(a, o.Currency))));
        report.Heading("To follow up").Table([new("What", 3), new("Amount", 1, true)],
        [
            new("Refunds of these days that nobody has confirmed as given back yet", x.Money(c.WaitingToGoBack)),
            new("Cash received outside a cashier shift", x.Money(c.OutsideShifts))
        ]);
        if (days > 1) // a longer period has one line for each day
            report.Heading("Day by day").Table(MethodColumns(days > 31 ? "Day" : "Day and method"), days > 31
                ? c.Days.Select(d => MethodSum($"{d.Day:ddd} {x.Day(d.Day)}", d.Methods, x.Money, false))
                : c.Days.SelectMany(d => d.Methods.Select(m => Method(m, x.Money)).Prepend(MethodSum($"{d.Day:ddd} {x.Day(d.Day)}", d.Methods, x.Money, true))), MethodTotal(c.Days.SelectMany(d => d.Methods), x.Money));
        return report;
    }

    private static Report Revenue(Report report, DocumentContext x, RevenueBreakdown r)
    {
        var (invoiced, credited) = (r.ByDepartment.Sum(d => d.Invoiced), r.ByDepartment.Sum(d => d.Credited));
        report.KeyFigures(new("Invoiced", x.Money(invoiced), Count(r.Invoices, "invoice")), new("Credited", x.Money(credited), Count(r.CreditNotes, "credit note")),
                new("Revenue", x.Money(invoiced - credited)), new("Average invoice", r.Invoices == 0 ? "—" : x.Money(Math.Round(invoiced / r.Invoices, 2))))
            .Note("Invoices count on the day of issue and credit notes on the day of approval, paid or not. Drafts and voided invoices are left out. The department is the one the attending doctor was in.");
        foreach (var (title, rows) in new[] { ("department", r.ByDepartment), ("service", r.ByService) })
        {
            var total = rows.Sum(d => d.Net);
            report.Heading($"By {title}");
            if (rows.Count > 1) report.Bars(rows.Where(d => d.Net > 0).Take(MostBars).Select(d => new Bar(d.Name, d.Net, x.Money(d.Net))));
            if (rows.Count(d => d.Net > 0) > MostBars) report.Note($"The {MostBars} largest. The table has all of them.");
            report.Table(
                [new(title == "service" ? "Service" : "Department", 3), new("Invoiced", 1.5, true), new("Credited", 1.5, true), new("Revenue", 1.5, true), new("Share", .8, true)],
                rows.Select(d => new Row(d.Name, x.Money(d.Invoiced), x.Money(d.Credited), new(x.Money(d.Net), Bold: true), Share(d.Net, total))),
                new("Total", x.Money(rows.Sum(d => d.Invoiced)), x.Money(rows.Sum(d => d.Credited)), x.Money(total), ""));
        }
        return report;
    }

    private static Report Balances(Report report, DocumentContext x, BalancesReport b)
    {
        var (insurer, undecided) = (b.Patients.Sum(p => p.Insurer), b.Patients.Sum(p => p.Undecided));
        report.KeyFigures(new("Owed in total", x.Money(b.Total), Count(b.Patients.Count, "patient")), new("By patients", x.Money(b.Patients.Sum(p => p.Patient))),
                new("Approved by insurers", x.Money(insurer)), new("With insurers, not decided", x.Money(undecided)))
            .Note($"What is owed today on issued invoices. Ages count from the {(b.FromDueDate ? "due date where an invoice has one, and otherwise from the day of issue" : "day of issue")}.");
        var ages = b.AgeGroups.Select((name, i) => (Name: name, Amount: b.Patients.Sum(p => p.Ages[i]))).ToList();
        if (b.Total > 0)
            report.Heading("Age of the debt").Bars(ages.Select(a => new Bar(a.Name, a.Amount, $"{x.Money(a.Amount)}  ({Share(a.Amount, b.Total)})")), b.Total);
        if (b.CreditBalances > 0 || b.OnVoided > 0)
            report.Heading("Not taken off above").Table([new("What", 3), new("Amount", 1, true)], new Row[]
            {
                new("Paid too much, to be refunded", x.Money(b.CreditBalances)), new("Paid on invoices that were voided later", x.Money(b.OnVoided))
            });
        if (b.Insurers.Count > 0)
            report.Heading("Insurers").Table([new("Insurer", 3), new("Claims", 1, true), new("Approved", 1.5, true), new("Not decided", 1.5, true)],
                b.Insurers.Select(i => new Row(i.Insurer, i.Claims.ToString("N0"), x.Money(i.Approved), x.Money(i.Undecided))),
                new("Total", b.Insurers.Sum(i => i.Claims).ToString("N0"), x.Money(b.Insurers.Sum(i => i.Approved)), x.Money(b.Insurers.Sum(i => i.Undecided))));
        return report.Heading("Patients").Table(
            [new("Patient", 2.2), .. b.AgeGroups.Select(g => new Column(g, 1.2, true)), new("Owed", 1.3, true), new("Of it by insurers", 1.3, true)],
            b.Patients.Select(p => new Row([new(p.PatientName, p.PatientMrn), .. p.Ages.Select(a => (Cell)(a == 0 ? "—" : x.Money(a))), new(x.Money(p.Balance), Bold: true), x.Money(p.Insurer + p.Undecided)])),
            new Row(["Total", .. ages.Select(a => (Cell)x.Money(a.Amount)), x.Money(b.Total), x.Money(insurer + undecided)]), "Nobody owes anything.");
    }

    private static Report Corrections(Report report, DocumentContext x, CorrectionsReport k)
    {
        var (back, credited) = (-k.Adjustments.Sum(a => a.Amount), k.Credits.Sum(n => n.Amount));
        Column[] columns = [new("Number", 1.5), new("Approved", 1.6), new("Invoice", 1.6), new("Reason", 2.2), new("Amount", 1.2, true)];
        return report.KeyFigures(new("Refunds and reversals", x.Money(back), Count(k.Adjustments.Count, "entry", "entries")), new("Credit notes", x.Money(credited), Count(k.Credits.Count, "credit note")))
            .Note("What was approved on these days. A refund that could not be given back counts against the others.")
            .Heading("Refunds and reversals")
            .Table(columns, k.Adjustments.Select(a => new Row(
                new(a.Number, $"{ViewHelpers.Words(a.Kind)} · {ViewHelpers.Method(a.Method)}{(a.Kind == AdjustmentKind.Refund && a.Status == RefundStatus.Approved ? " · not given back yet" : "")}"),
                new(x.DateAndTime(a.AtUtc), a.ApprovedBy), new(a.InvoiceNumber, a.PatientName), a.Reason, new(x.Money(-a.Amount), Bold: true))), new("Total", "", "", "", x.Money(back)))
            .Heading("Credit notes")
            .Table(columns, k.Credits.Select(n => new Row(new(n.Number, ViewHelpers.Words(n.Cause)), new(x.DateAndTime(n.AtUtc), n.ApprovedBy), new(n.InvoiceNumber, n.PatientName),
                n.Reason, new(x.Money(n.Amount), Bold: true))), new("Total", "", "", "", x.Money(credited)));
    }

    private static Report Shifts(Report report, DocumentContext x, ShiftsReport t)
    {
        var missing = -t.Shifts.Where(s => s.Variance < 0).Sum(s => s.Variance ?? 0);
        report.KeyFigures(new("Shifts", t.Shifts.Count.ToString("N0"), $"{t.Shifts.Count(s => s.Status == ShiftStatus.Open)} still open"),
                new("Waiting for a review", t.Shifts.Count(s => s.Status == ShiftStatus.Closed).ToString("N0")),
                new("Missing in counted drawers", x.Money(missing), Tone: missing > 0 ? Tone.Bad : Tone.Plain),
                new("Too much in counted drawers", x.Money(t.Shifts.Where(s => s.Variance > 0).Sum(s => s.Variance ?? 0))))
            .Note("Shifts that were opened on these days.");
        var others = t.Shifts.SelectMany(s => s.Other).Where(o => o.Counted is not null).GroupBy(o => o.Currency).ToList();
        if (others.Count > 0)
            report.Heading("Other currencies in counted drawers").Table([new("Currency", 1), new("Missing", 1, true), new("Too much", 1, true)],
                others.Select(g => new Row(g.Key, HospitalCurrency.Format(-g.Where(o => o.Variance < 0).Sum(o => o.Variance ?? 0), g.Key),
                    HospitalCurrency.Format(g.Where(o => o.Variance > 0).Sum(o => o.Variance ?? 0), g.Key))));
        return report.Heading("Shifts").Table(
            [new("Opened", 1.5), new("Closed", 1.5), new("Cashier", 1.6), new("Status", 1.4), new("Opening", 1.2, true), new("Expected", 1.2, true), new("Counted", 1.2, true), new("Difference", 1.2, true)],
            t.Shifts.Select(s => new Row(x.DateAndTime(s.OpenedAtUtc), s.ClosedAtUtc is { } closed ? x.DateAndTime(closed) : "—", s.CashierName,
                new(s.Status, s.ReviewedBy is { } by ? $"by {by}" : null),
                new(x.Money(s.OpeningCash), Others(s, o => o.Opening)), new(x.Money(s.ExpectedCash), Others(s, o => o.Expected)),
                new(s.CountedCash is { } counted ? x.Money(counted) : "—", Others(s, o => o.Counted)),
                new(s.Variance is { } off ? x.Money(off) : "—", Others(s, o => o.Variance), true, s.Variance < 0 ? Tone.Bad : Tone.Plain))), empty: "There were no shifts.");

        static string? Others(ShiftSummary shift, Func<DrawerCash, decimal?> amount) =>
            string.Join('\n', shift.Other.Where(o => amount(o) is not null).Select(o => HospitalCurrency.Format(amount(o)!.Value, o.Currency))) is { Length: > 0 } text ? text : null;
    }

    public static Report Shift(DocumentContext x, ShiftReport r)
    {
        var s = r.Shift;
        var report = new Report(x, "Cashier report", s.CashierName, x.Date(s.OpenedAtUtc));
        if (s.Status == ShiftStatus.Open) report.Warning("This shift is still open.");
        report.KeyFigures(new("Cash that should be there", x.Money(s.ExpectedCash)), new("Counted", s.CountedCash is { } counted ? x.Money(counted) : "Not counted yet"),
                new("Difference", s.Variance is { } v ? Difference(v, x.Money) : "—", Tone: s.Variance < 0 ? Tone.Bad : s.Variance == 0 ? Tone.Good : Tone.Plain))
            .Facts(("Cashier", s.CashierName), ("Status", s.Status), ("Opened", x.DateAndTime(s.OpenedAtUtc)), ("Closed", s.ClosedAtUtc is { } closed ? x.DateAndTime(closed) : null),
                ("Reviewed by", s.ReviewedBy is null ? null : $"{s.ReviewedBy}, {x.DateAndTime(r.ReviewedAtUtc!.Value)}"), ("Review note", r.ReviewNote), ("Explanation", r.VarianceExplanation));

        var drawers = s.Other.Prepend(new DrawerCash(x.Issuer.Currency ?? "", s.OpeningCash, s.ExpectedCash, s.CountedCash)).ToList();
        report.Heading("Cash in the drawer").Table(
            [new("Currency", 1), new("Opening", 1.2, true), new("In the shift", 1.2, true), new("Should be there", 1.2, true), new("Counted", 1.2, true), new("Difference", 1.6, true)],
            drawers.Select(d =>
            {
                string In(decimal amount) => HospitalCurrency.Format(amount, d.Currency);
                return new Row(d.Currency.Length == 0 ? "—" : d.Currency, In(d.Opening), In(d.Expected - d.Opening), new(In(d.Expected), Bold: true), d.Counted is { } c ? In(c) : "—",
                    new(d.Variance is { } off ? Difference(off, In) : "—", Tone: d.Variance < 0 ? Tone.Bad : Tone.Plain));
            }));

        report.Heading("By payment method");
        if (r.Entries.Any(e => e.Currency is not null)) report.Note($"Payments in other currencies are in here with their worth in {x.Issuer.Currency}.");
        return report.Table(MethodColumns("Method"), r.Methods.Select(m => Method(m, x.Money)), MethodTotal(r.Methods, x.Money))
            .Heading($"Payments and corrections ({r.Entries.Count})")
            .Table([new("Time", 1), new("Invoice", 2), new("What", 1.5), new("Amount", 1.4, true)],
                r.Entries.Select(e => new Row(x.Clock.ToLocal(e.AtUtc).ToString(x.Clock.TimeFormat), new(e.InvoiceNumber, e.PatientName), new(ViewHelpers.Words(e.Kind), ViewHelpers.Method(e.Method)),
                    new(x.Money(e.Amount), e.CurrencyAmount is { } handed ? HospitalCurrency.Format(handed, e.Currency) : null))),
                r.Entries.Count == 0 ? null : new("Total", "", "", x.Money(r.Entries.Sum(e => e.Amount))))
            .Signatures("Cashier (signature)");
    }

    /// <param name="r">Approved; one that was only asked for is not a receipt.</param>
    public static Report Refund(DocumentContext x, RefundResponse r)
    {
        var reversal = r.Kind == RefundKind.Reversal;
        var report = new Report(x, reversal ? "Payment reversal" : "Refund receipt", r.Number, x.DateAndTime(r.ClosedAtUtc ?? r.DecidedAtUtc ?? r.RequestedAtUtc))
            .Facts(("Patient", r.PatientName), ("MRN", r.PatientMrn), ("Invoice", r.InvoiceNumber), ("Payment received by", r.PaymentTakenBy),
                ("Payment", x.Money(r.PaymentAmount) + (r.PaymentCurrencyAmount is { } handed ? $" (paid as {HospitalCurrency.Format(handed, r.Currency)} at {BillingDocuments.Rate(r.ExchangeRate)})" : "")),
                ("Paid", $"{ViewHelpers.Method(r.PaymentMethod)}, {x.DateAndTime(r.PaidAtUtc)}"),
                ("Asked for by", $"{r.RequestedBy}, {x.DateAndTime(r.RequestedAtUtc)}"),
                ("Approved by", r.DecidedBy is null ? null : $"{r.DecidedBy}, {x.DateAndTime(r.DecidedAtUtc!.Value)}"),
                ("Note", r.DecisionNote),
                ("Given back by", r.Status == RefundStatus.Returned ? $"{r.ClosedBy}, {ViewHelpers.Method(r.ReturnMethod!)}{(r.ReturnReference is null ? "" : $", reference {r.ReturnReference}")}"
                    : reversal ? null : "Not confirmed as given back yet"))
            .Prose("Reason", r.Reason).Heading("Amount");
        var amounts = new List<(string, string, bool)> { (reversal ? "Payment reversed" : "Refund", x.Money(r.Amount), true) };
        if (r.CurrencyAmount is { } other) amounts.Add(("In the currency of the payment", HospitalCurrency.Format(other, r.Currency), false));
        report.Amounts([.. amounts]);
        return reversal ? report : report.Signatures("Received by (signature)");
    }

    public static Report CreditNote(DocumentContext x, CreditNoteResponse n) =>
        new Report(x, "Credit note", n.Number, x.Date(n.DecidedAtUtc ?? n.RequestedAtUtc))
            .Facts(("Patient", n.PatientName), ("MRN", n.PatientMrn), ("For invoice", n.InvoiceNumber), ("Cause", ViewHelpers.Words(n.Cause)),
                ("Asked for by", $"{n.RequestedBy}, {x.DateAndTime(n.RequestedAtUtc)}"), ("Approved by", n.DecidedBy is null ? null : $"{n.DecidedBy}, {x.DateAndTime(n.DecidedAtUtc!.Value)}"),
                ("Note", n.DecisionNote))
            .Prose("Reason", n.Reason)
            .Heading("What is credited")
            .Table([new("Code", 1), new("Invoice line", 4), new("Credit", 1.4, true)], n.Lines.Select(l => new Row(l.Code, l.Description, x.Money(l.Amount))))
            .Amounts(("Credit", x.Money(n.Amount), true));

    // ── Helpers ──────────────────────────────────────────────────────────────

    internal static string Share(decimal part, decimal whole) => whole <= 0 ? "—" : (part / whole).ToString("0.0%", System.Globalization.CultureInfo.InvariantCulture);

    internal static string Count(int count, string one, string? many = null) => $"{count:N0} {(count == 1 ? one : many ?? one + "s")}";

    /// <summary>A column of a chart, with a value short enough to stand over it: "12.4K".</summary>
    internal static Bar Bar(string label, decimal value) => new(label, value, Math.Abs(value) switch
    {
        0 => "",
        >= 1_000_000 => Short(value / 1_000_000) + "M",
        >= 10_000 => Short(value / 1000) + "K",
        _ => value.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture)
    });

    private static string Short(decimal value) => value.ToString("#,0.#", System.Globalization.CultureInfo.InvariantCulture);

    private static string Difference(decimal off, Func<decimal, string> money) => off == 0 ? "None" : $"{money(Math.Abs(off))} {(off < 0 ? "missing" : "too much")}";

    private static Column[] MethodColumns(string first) => [new(first, 1.8), new("Received", 1.4, true), new("Refunded", 1.4, true), new("Reversed", 1.4, true), new("Net", 1.4, true)];

    private static Row Method(MethodTotals m, Func<decimal, string> money) =>
        new(ViewHelpers.Method(m.Method), money(m.Received), money(m.Refunded), money(m.Reversed), new(money(m.Net), Bold: true));

    private static Row MethodTotal(IEnumerable<MethodTotals> methods, Func<decimal, string> money) => MethodSum("Total", [.. methods], money, false);

    private static Row MethodSum(string name, IReadOnlyList<MethodTotals> m, Func<decimal, string> money, bool group) =>
        new(name, money(m.Sum(t => t.Received)), money(m.Sum(t => t.Refunded)), money(m.Sum(t => t.Reversed)), money(m.Sum(t => t.Net))) { IsGroup = group };
}
