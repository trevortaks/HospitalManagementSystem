using HospitalMS.Business.Models;
using HospitalMS.Common.Time;
using HospitalMS.Data.Persistence.Entities;
using HospitalMS.Web.Documents;
using HospitalMS.Web.Models;
using UglyToad.PdfPig;

namespace HospitalMS.Tests.UnitTests;

/// <summary>
/// The PDF documents with made-up data. To look at them, set HOSPITALMS_TEST_DOCUMENTS to a folder: the tests write them there.
/// </summary>
public sealed class DocumentTests
{
    private static readonly DateTime Now = new(2026, 3, 17, 9, 30, 0, DateTimeKind.Utc);
    private static readonly DateOnly First = new(2026, 3, 1), Last = new(2026, 3, 31);
    private static readonly Guid Id = Guid.NewGuid();

    // One blue pixel.
    private static readonly byte[] Logo = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNkYPhfDwAChwGA60e6kgAAAABJRU5ErkJggg==");

    private static readonly HospitalIdentity Hospital = new(3, "St Mary's Mission Hospital", "St Mary's", "12 Hospital Road\nHarare", "P.O. Box 77, Harare",
        "+263 24 270 0000", "accounts@stmarys.example", "stmarys.example", "HR-2041", "10023456", "Thank you. Questions about this document: accounts@stmarys.example.", "USD", true);

    private static readonly DocumentContext Context = new(new HospitalClock(TimeZoneInfo.FindSystemTimeZoneById("Africa/Harare"), new Fixed()), Hospital, Logo, "t.moyo");

    private sealed class Fixed : TimeProvider { public override DateTimeOffset GetUtcNow() => Now; }

    private static byte[] Make(string name, Report report)
    {
        var pdf = report.ToPdf();
        if (Environment.GetEnvironmentVariable("HOSPITALMS_TEST_DOCUMENTS") is { Length: > 0 } folder)
        {
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(Path.Combine(folder, $"{name}.pdf"), pdf);
        }
        return pdf;
    }

    private static byte[] Finance(string name, object data, params LedgerDifference[] differences) =>
        Make(name, FinanceDocuments.For(Context, new FinanceReportPage(name, First, Last, data, differences)));

    private static void AssertContains(string text, params string[] parts) { foreach (var part in parts) Assert.Contains(part, text); }

    // ── The frame ────────────────────────────────────────────────────────────

    [Fact]
    public void EveryPage_SaysWhatItIs_AndWhichOfHowMany()
    {
        var pages = PdfText.Pages(Finance("balances", Balances(150)));

        Assert.True(pages.Count > 3);
        AssertContains(pages[0], "St Mary's Mission Hospital", "Trading as St Mary's", "12 Hospital Road", "Tax no. 10023456", "Outstanding balances");
        for (var i = 0; i < pages.Count; i++) AssertContains(pages[i], "Outstanding balances", $"Page {i + 1} of {pages.Count}", "Made on 17 Mar 2026, 11:30 by t.moyo", "Over 90 days");
        Assert.Contains("Questions about this document", pages[^1]);
    }

    [Fact]
    public void ALogoThatCannotBeRead_IsLeftOut_AndAPlainHospitalNeedsNone()
    {
        var plain = Context with { Issuer = HospitalIdentity.Default, Logo = null, PreparedBy = null };
        Assert.Contains("Active items", PdfText.Read(AnalyticsDocuments.Inventory(plain, new(0, 0, [])).ToPdf()));
        Assert.Contains("Active items", PdfText.Read(AnalyticsDocuments.Inventory(Context with { Logo = [1, 2, 3] }, new(0, 0, [])).ToPdf()));
    }

    [Fact]
    public void ManyAtTheSameTime_DoNotDisturbEachOther()
    {
        var pages = new string[24];
        Parallel.For(0, pages.Length, i => pages[i] = PdfText.Read(AnalyticsDocuments.Inventory(Context, new(1000 + i, 0, [])).ToPdf()));
        for (var i = 0; i < pages.Length; i++) Assert.Contains((1000 + i).ToString("N0"), pages[i]);
    }

    // ── Finance ──────────────────────────────────────────────────────────────

    private static MethodTotals[] Methods(decimal cash) => [new("Cash", cash, 40, 0), new("MobileMoney", cash / 2, 0, 25), new("EcoCash", 300, 0, 0)];

    [Fact]
    public void Collections_ShowEachDay_AndAddUp()
    {
        var days = Enumerable.Range(0, 31).Where(i => i % 7 != 6)
            .Select(i => new DayCollections(First.AddDays(i), i == 9 ? [new("Cash", 0, 700, 0)] : Methods(800 + 137 * (i % 5)))).ToList();
        var all = days.SelectMany(d => d.Methods).GroupBy(m => m.Method).Select(g => new MethodTotals(g.Key, g.Sum(m => m.Received), g.Sum(m => m.Refunded), g.Sum(m => m.Reversed))).ToList();
        var text = PdfText.Read(Finance("collections", new CollectionsReport(First, Last, days, all, 40, 125.5m, [new("ZWG", new("Cash", 25400, 0, 0))])));

        AssertContains(text, "1 Mar 2026 – 31 Mar 2026", $"USD {all.Sum(m => m.Received):N2}", $"USD {all.Sum(m => m.Net):N2}", "Mobile money", "EcoCash", "USD 125.50", "ZWG 25,400.00",
            "Tue 10 Mar 2026", "USD -700.00", "Net per day, in USD. Highest:");
    }

    [Fact]
    public void Collections_OfOneDay_AndOfNothing()
    {
        var day = new CollectionsReport(First, First, [new(First, Methods(100))], Methods(100), 0, 0, []);
        var text = PdfText.Read(FinanceDocuments.For(Context, new FinanceReportPage("collections", First, First, day, [])).ToPdf());
        Assert.DoesNotContain("Day by day", text);
        Assert.Contains("Nothing was recorded", PdfText.Read(FinanceDocuments.For(Context, new FinanceReportPage("collections", First, Last, new CollectionsReport(First, Last, [], [], 0, 0, []), [])).ToPdf()));
    }

    [Fact]
    public void Collections_OfAYear_AreDrawnByMonth()
    {
        var from = new DateOnly(2025, 4, 1);
        var days = Enumerable.Range(0, 365).Select(i => new DayCollections(from.AddDays(i), Methods(500 + 3 * i))).ToList();
        var report = new CollectionsReport(from, Last, days, Methods(500), 0, 0, []);
        var text = PdfText.Read(Make("collections-year", FinanceDocuments.For(Context, new FinanceReportPage("collections", from, Last, report, []))));
        AssertContains(text, "Net collections by month", "Apr 25", "Mar 26");
    }

    [Fact]
    public void Revenue_ByDepartmentAndService()
    {
        RevenueRow[] services = [.. Enumerable.Range(1, 45).Select(i => new RevenueRow($"SV{i:00} {(i == 1 ? "Consultation with a specialist, first visit, with a very long description that needs more lines" : $"Service {i}")}", 9000 / i, i % 9 == 0 ? 50 : 0))];
        RevenueRow[] departments = [new("Surgery", 21000, 100), new("Maternity", 9000, 0), new("No department", services.Sum(s => s.Invoiced) - 30000, services.Sum(s => s.Credited) - 100)];
        var text = PdfText.Read(Finance("revenue", new RevenueBreakdown(First, Last, departments, services, 212, 4), new LedgerDifference(Id, "INV-000077", 10, 20, 0, 0)));

        AssertContains(text, "212 invoices", "4 credit notes", "Average invoice", "SV45 Service 45", "The totals of 1 invoice do not agree", "INV-000077", "Maternity");
    }

    private static BalancesReport Balances(int patients) => new(new(2026, 3, 17), true, ["0–30 days", "31–60 days", "61–90 days", "Over 90 days"],
        [.. Enumerable.Range(1, patients).Select(i => new DebtRow(Id, $"Patient Number{i}", $"MRN-{i:00000}", 2, 1000 + i, 200, 100, [500 + i, 300, 0, 200]))],
        [new("Cimas Medical Aid", 12, 1800, 900), new("PSMAS", 4, 200, 100)], 55, 20);

    [Fact]
    public void Balances_HaveEveryPatient_AndTheAgeOfTheDebt()
    {
        var text = PdfText.Read(Finance("balances", Balances(150)));
        AssertContains(text, "As of 17 Mar 2026", "150 patients", $"USD {Balances(150).Total:N2}", "MRN-00001", "MRN-00150", "Cimas Medical Aid", "due date where an invoice has one", "USD 55.00");
    }

    [Fact]
    public void AReportWithThousandsOfLines_IsMadeInAReasonableTime()
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var pdf = FinanceDocuments.For(Context, new FinanceReportPage("balances", First, Last, Balances(3000), [])).ToPdf();
        Console.WriteLine($"3000 patients: {watch.Elapsed.TotalSeconds:0.0} s, {pdf.Length / 1024} KB");
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(30), $"It took {watch.Elapsed}.");
    }

    [Fact]
    public void Corrections_AreListed_WithTheirReasons()
    {
        var text = PdfText.Read(Finance("corrections", new CorrectionsReport(First, Last,
            [new(Id, "RF-000001", "Refund", Now, Id, "INV-000004", "Jane Banda", "Cash", -30, "Paid twice at the desk", "Ben Ncube", RefundStatus.Approved)],
            [new(Id, "CN-000001", Now, Id, "INV-000005", "Peter Dube", "CancelledService", 45.5m, "Seen by mistake", "Ben Ncube")])));
        AssertContains(text, "RF-000001", "not given back yet", "USD 30.00", "Cancelled service", "USD 45.50", "Seen by mistake");
    }

    private static readonly ShiftSummary Closed = new(Id, "Ann Sibanda", ShiftStatus.Closed, Now.AddHours(-5), Now, 50, 480, 479, -1, null, [new("ZWG", 0, 2540, 2540)]);

    [Fact]
    public void Shifts_ShowWhatIsMissing_InEachCurrency()
    {
        var text = PdfText.Read(Finance("shifts", new ShiftsReport(First, Last,
            [Closed, Closed with { Status = ShiftStatus.Reviewed, ReviewedBy = "Ben Ncube", CountedCash = 485, Variance = 5 }, new(Id, "Tom Phiri", ShiftStatus.Open, Now, null, 50, 50, null, null, null, [])])));
        AssertContains(text, "1 still open", "USD 1.00", "USD 5.00", "ZWG 2,540.00", "by Ben Ncube", "Tom Phiri");
    }

    [Fact]
    public void Shift_Refund_AndCreditNote()
    {
        var shift = PdfText.Read(Make("shift", FinanceDocuments.Shift(Context, new ShiftReport(Closed, "Wrong change", null, null, Methods(430),
            [new(Now.AddHours(-3), "Payment", "Cash", 100, Id, "INV-000004", "Jane Banda", "ZWG", 2540), new(Now.AddHours(-1), "Refund", "Cash", -30, Id, "INV-000004", "Jane Banda", null, null)], false))));
        AssertContains(shift, "Ann Sibanda", "USD 1.00 missing", "Wrong change", "ZWG 2,540.00", "Payments and corrections (2)", "USD 70.00", "Cashier (signature)");

        var refund = new RefundResponse(Id, "RF-000001", RefundKind.Refund, RefundStatus.Returned, 30, "Paid twice at the desk", Id, "INV-000004", "Jane Banda", "MRN-00001", Id, 100, "Cash", Now.AddDays(-2), "Ann Sibanda",
            Now.AddDays(-1), "Ann Sibanda", Now, "Ben Ncube", null, Now, "Tom Phiri", "BankTransfer", "TX-1", null, null, Hospital, Currency: "ZWG", CurrencyAmount: 762, PaymentCurrencyAmount: 2540, ExchangeRate: 25.4m);
        AssertContains(PdfText.Read(Make("refund", FinanceDocuments.Refund(Context, refund))), "Refund receipt", "USD 30.00", "ZWG 762.00", "ZWG 2,540.00 at 25.4", "reference TX-1", "Received by (signature)");
        Assert.DoesNotContain("signature", PdfText.Read(FinanceDocuments.Refund(Context, refund with { Kind = RefundKind.Reversal, Status = RefundStatus.Approved }).ToPdf()));

        AssertContains(PdfText.Read(Make("credit-note", FinanceDocuments.CreditNote(Context, new CreditNoteResponse(Id, "CN-000001", CreditNoteStatus.Approved, "CancelledService", "Seen by mistake", 45.5m, Id,
            "INV-000005", "Peter Dube", "MRN-00002", Now, "Ann Sibanda", Now, "Ben Ncube", null, [new(Id, "CONS", "Consultation", 45.5m)], Hospital)))), "Credit note", "Consultation", "USD 45.50", "Cancelled service");
    }

    // ── Billing ──────────────────────────────────────────────────────────────

    private static InvoiceResponse Invoice(string status) => new(Id, "INV-000004", Id, "Jane Banda", "MRN-00001", null, status, 200, 20, 15, 195, 100, 65, Now.AddDays(30), "internal remark", "Ann Sibanda", Now, Now,
        [new(Id, Id, "CONS", "Consultation", 1, 80, 80, true), new(Id, Id, "XR-CH", "Chest X-ray, two views", 2, 60, 120)],
        [new(Id, Id, 100, "Cash", null, "private remark", "Ann Sibanda", Now, 0, "ZWG", 2540, 25.4m)], Hospital, 30,
        [new(Id, "CN-000001", InvoiceCorrection.CreditNote, CreditNoteStatus.Approved, 30, "Seen by mistake", Now, null)]);

    [Fact]
    public void Invoice_ShowsHowTheBalanceComesAbout_AndNoRemarks()
    {
        var text = PdfText.Read(Make("invoice", BillingDocuments.Invoice(Context, Invoice(InvoiceStatus.PartiallyPaid))));
        AssertContains(text, "Tax invoice", "Chest X-ray, two views", "USD 200.00", "USD -20.00", "USD 15.00", "USD 195.00", "USD -30.00", "USD 65.00", "ZWG 2,540.00 at 25.4", "CN-000001");
        Assert.DoesNotContain("remark", text);

        Assert.Contains("has not been issued", PdfText.Read(BillingDocuments.Invoice(Context, Invoice(InvoiceStatus.Draft)).ToPdf()));
        var voided = PdfText.Read(BillingDocuments.Invoice(Context, Invoice(InvoiceStatus.Voided)).ToPdf());
        Assert.Contains("was voided", voided);
        Assert.DoesNotContain("Balance due", voided);
    }

    [Fact]
    public void Receipt_AndClaim()
    {
        var receipt = PdfText.Read(Make("receipt", BillingDocuments.Receipt(Context, new PaymentReceipt("RC-000009", Id, "INV-000004", "Jane Banda", "MRN-00001", 100, "Cash", null, "Ann Sibanda", Now, 195, 0, 95, false,
            Hospital, 0, 10, "ZWG", 2540, 25.4m))));
        AssertContains(receipt, "RC-000009", "USD 100.00", "Still to be paid", "USD 95.00", "USD 10.00 of this payment was refunded", "ZWG 2,540.00, at 25.4 for 1 USD");
        Assert.DoesNotContain("USD -0.00", receipt);

        var claim = PdfText.Read(Make("claim", BillingDocuments.Claim(Context, new ClaimForm(Id, "CL-55", "Submitted", Now, Id, "INV-000004", "Issued", Now, "Jane Banda", "MRN-00001", new(1990, 5, 1), "Dr Moyo", Id,
            "Cimas Medical Aid", "778899", "G1", "Cimas 2026", "Primary", Hospital, [new("01001", "Consultation", 1, 80, 61, "internal comparison"), new(null, "Dressing", 2, 20, null, null)]))));
        AssertContains(claim, "Medical aid claim", "CL-55", "778899", "01001", "USD 100.00", "1 May 1990");
        Assert.DoesNotContain("USD 61.00", claim); // the comparison with the tariff is for the hospital only
        Assert.DoesNotContain("internal comparison", claim);
    }

    // ── Clinical ─────────────────────────────────────────────────────────────

    [Fact]
    public void LabReport_MarksWhatIsOutsideTheReference_AndKeepsItsSigns()
    {
        LabResultResponse Result(string name, string value, string unit, string range, string flag) => new(Id, Id, name, value, unit, range, flag, "Lee Lab", Now);
        var order = new LabOrderResponse(Id, Id, Id, "Zoë Banda-Müller", "MRN-00001", Id, "Dr Moyo", Id, "UE", "Urea and electrolytes", null, "Routine", LabOrderStatus.Resulted, Now.AddHours(-4), Now.AddHours(-3), Now,
            "internal lab note", [Result("Potassium", "2.4", "mmol/L", "3.5–5.1", LabResultFlag.CriticalLow), Result("eGFR", "≥ 90", "mL/min/1.73 m²", "≥ 60", LabResultFlag.Normal), Result("β-hCG", "<5", "µIU/mL", "≤ 5", LabResultFlag.Normal)],
            Now, "Dr Moyo", new(1990, 5, 1));
        var text = PdfText.Read(Make("lab", ClinicalDocuments.LabReport(Context, order)));
        AssertContains(text, "Zoë Banda-Müller", "born 1 May 1990", "Critically low", "Potassium (critically low)", "≥ 90", "≤ 5", "β-hCG", "µIU/mL", "Reviewed by Dr Moyo");
        Assert.DoesNotContain("internal lab note", text);

        text = PdfText.Read(ClinicalDocuments.LabReport(Context, order with { Status = LabOrderStatus.Collected, Results = [] }).ToPdf());
        AssertContains(text, "not the final results", "No results have been recorded yet");
    }

    [Fact]
    public void VeryLongTexts_ContinueOnTheNextPages_Whole()
    {
        var findings = string.Join("\n", Enumerable.Range(1, 200).Select(i => $"Finding {i}: no focal consolidation, no effusion, and the heart is of normal size for the age."));
        var pages = PdfText.Pages(Make("imaging", ClinicalDocuments.ImagingReport(Context, new ImagingRequestResponse(Id, Id, Id, "Jane Banda", "MRN-00001", Id, "Dr Moyo", "X-Ray", "Chest", "Cough for 3 weeks", "Routine", "Reported", Now,
            new(Id, Id, Id, "Dr Ray", findings, "Normal chest → no follow-up.", Now, null)))));
        var text = string.Join(' ', pages);
        Assert.True(pages.Count > 3);
        for (var i = 1; i <= 200; i++) Assert.Contains($"Finding {i}:", text);
        AssertContains(text, "Normal chest → no follow-up", "Reported by Dr Ray", "Cough for 3 weeks");
    }

    [Fact]
    public void Prescription_VisitSummary_AndDischargeSummary()
    {
        var prescription = new PrescriptionResponse(Id, Id, Id, "Jane Banda", "MRN-00001", Id, "Dr Moyo", Id, "Amoxicillin", "Amoxil", "Capsule", "500 mg", "Oral", "1 capsule", "Three times a day", 7, null,
            "Take with food.\nFinish the course.", PrescriptionStatus.Active, false, Now, null, null, new(1990, 5, 1));
        var text = PdfText.Read(Make("prescription", ClinicalDocuments.Prescription(Context, prescription)));
        AssertContains(text, "Amoxicillin 500 mg (Amoxil)", "7 days", "Finish the course.", "Dr Moyo (signature)");
        Assert.DoesNotContain("not valid", text);
        Assert.Contains("not valid for dispensing", PdfText.Read(ClinicalDocuments.Prescription(Context, prescription with { Status = PrescriptionStatus.Cancelled }).ToPdf()));

        text = PdfText.Read(Make("visit", ClinicalDocuments.VisitSummary(Context, new EncounterResponse(Id, Id, "Jane Banda", "MRN-00001", null, Id, "Dr Moyo", "Outpatient", Now, null, "Headache", "internal history",
            "internal examination", "Migraine", "Rest", null, false, Now, null, [], []))));
        AssertContains(text, "Not finished yet", "Headache", "Migraine");
        Assert.DoesNotContain("internal", text);

        text = PdfText.Read(Make("discharge", ClinicalDocuments.DischargeSummary(Context, new AdmissionResponse(Id, 1, Id, "Jane Banda", "MRN-00001", new(1990, 5, 1), "Female", "Penicillin", Id, Id, "Dr Moyo", "Discharged",
            "Severe asthma", Now.AddDays(-4), "Sister Zulu", "Home", "Acute asthma", "Nebulised and given steroids.", "Well", "Salbutamol inhaler", "Clinic in 2 weeks", Now, "Dr Moyo", null, null, 4, [], [], null!, []))));
        AssertContains(text, "Allergies", "Penicillin", "Not yet left", "Salbutamol inhaler", "Approved by Dr Moyo, 17 March 2026, 11:30");
    }

    // ── Analytics ────────────────────────────────────────────────────────────

    [Fact]
    public void Analytics_AndTheOverview_WithAndWithoutMoney()
    {
        var beds = new BedOccupancyReport(60, 47, 13, 78.3m, [new(Id, "Maternity", 20, 20, 100), new(Id, "General", 30, 22, 73.3m), new(Id, "Paediatrics", 10, 5, 50)]);
        var stock = new InventoryStatusReport(240, 2, [new(Id, "GLV-M", "Gloves, medium", "box", 0, 40), new(Id, "SAL-09", "Saline 0.9 %", "bag", 12, 50)]);
        MonthlyRevenue[] months = [.. Enumerable.Range(0, 12).Where(i => i != 5).Select(i => First.AddMonths(i - 11)).Select((m, i) => new MonthlyRevenue(m.Year, m.Month, "", 9000 + 1375.5m * i))];
        var revenue = new RevenueReport(250000, 18250.75m, months, [new("Cash", 180000), new("MobileMoney", 70000)]);
        var summary = new DashboardSummary(4210, 96, 34, 180, 47, 60, 78.3m, 3, 18250.75m, 2);

        AssertContains(PdfText.Read(Make("overview", AnalyticsDocuments.Overview(Context, summary, beds, stock, revenue))), "4,210", "78.3%", "Gloves, medium", "Out of stock", "Collected by month", "USD 18,250.75");
        Assert.DoesNotContain("Collected", PdfText.Read(AnalyticsDocuments.Overview(Context, summary, beds, stock, null).ToPdf()));
        AssertContains(PdfText.Read(Make("occupancy", AnalyticsDocuments.Occupancy(Context, beds))), "Maternity", "100%", "Paediatrics");
        AssertContains(PdfText.Read(Make("inventory", AnalyticsDocuments.Inventory(Context, stock))), "240", "SAL-09");
        AssertContains(PdfText.Read(Make("analytics-revenue", AnalyticsDocuments.Revenue(Context, revenue))), "USD 250,000.00", "Mobile money", "72.0%", "April 2025", "Sep 25");
        AssertContains(PdfText.Read(Make("patients", AnalyticsDocuments.Patients(Context, new(4210, [new("Female", 2300), new("Male", 1900), new("Unknown", 10)],
            [new("0–17", 900), new("18–34", 1400), new("35–54", 1100), new("55–74", 600), new("75+", 210)], [.. months.Select((m, i) => new MonthlyCount(m.Year, m.Month, "", 40 + i * 7))])))), "54.6%", "75+", "March 2026");

        Assert.Contains("There are no wards yet", PdfText.Read(AnalyticsDocuments.Overview(Context, new(0, 0, 0, 0, 0, 0, 0, 0, 0, 0), new(0, 0, 0, 0, []), new(0, 0, []), new(0, 0, [], [])).ToPdf()));
    }

    [Fact]
    public void TheFile_CarriesItsTitle()
    {
        using var pdf = PdfDocument.Open(BillingDocuments.Invoice(Context, Invoice(InvoiceStatus.Issued)).ToPdf());
        Assert.Equal("Tax invoice – INV-000004", pdf.Information.Title);
    }
}
