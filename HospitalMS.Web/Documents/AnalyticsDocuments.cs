using System.Globalization;
using HospitalMS.Business.Models;

namespace HospitalMS.Web.Documents;

/// <summary>The reports about the hospital as a whole. They show how things are at the moment they are made.</summary>
internal static class AnalyticsDocuments
{
    private const decimal AlmostFull = 90;

    private static Report For(DocumentContext x, string title) => new(x, title, $"As of {x.Day(x.Clock.Today)}");

    private static string Number(int count) => count.ToString("N0", CultureInfo.InvariantCulture);
    private static string Percent(decimal rate) => rate.ToString("0.#", CultureInfo.InvariantCulture) + "%";

    /// <param name="revenue">Null for those who may not see it.</param>
    public static Report Overview(DocumentContext x, DashboardSummary d, BedOccupancyReport beds, InventoryStatusReport stock, RevenueReport? revenue)
    {
        var report = For(x, "Hospital overview")
            .KeyFigures(new("Patients", Number(d.TotalPatients), $"{Number(d.NewPatientsThisMonth)} new this month"), new("Appointments today", Number(d.AppointmentsToday)),
                new("Bed occupancy", Percent(d.OccupancyRate), $"{Number(d.OccupiedBeds)} of {Number(d.TotalBeds)} beds", d.OccupancyRate > AlmostFull ? Tone.Bad : Tone.Plain))
            .KeyFigures(new("Outstanding balance", x.Money(d.OutstandingInvoiceBalance), "on issued invoices"),
                new("Open maintenance requests", Number(d.OpenMaintenanceRequests)), new("Low stock items", Number(d.LowStockItemCount), Tone: d.LowStockItemCount > 0 ? Tone.Bad : Tone.Good));
        if (revenue is not null) Months(report, x, revenue);
        Wards(report.Heading("Beds by ward"), beds);
        return Stock(report.Heading("Stock to reorder"), stock);
    }

    public static Report Patients(DocumentContext x, PatientDemographicsReport p)
    {
        var report = For(x, "Patient demographics").KeyFigures(new("Patients", Number(p.TotalPatients)),
            new("New in the last 12 months", Number(p.NewPatientsPerMonth.Sum(m => m.Count))),
            new("New this month", Number(p.NewPatientsPerMonth.Where(m => m.Year == x.Clock.Today.Year && m.Month == x.Clock.Today.Month).Sum(m => m.Count))));
        foreach (var (title, name, rows) in new[] { ("By gender", "Gender", p.ByGender), ("By age", "Age in years", p.ByAgeGroup) })
            report.Heading(title).Bars(rows.Select(r => new Bar(r.Label, r.Count, FinanceDocuments.Share(r.Count, p.TotalPatients))), p.TotalPatients)
                .Table([new(name, 3), new("Patients", 1, true), new("Share", 1, true)],
                    rows.Select(r => new Row(r.Label, Number(r.Count), FinanceDocuments.Share(r.Count, p.TotalPatients))), new("Total", Number(rows.Sum(r => r.Count)), ""), "There are no patients yet.");
        var months = Filled(p.NewPatientsPerMonth.Select(m => (m.Year, m.Month, (decimal)m.Count)));
        return report.Heading("New patients by month").Columns(months, "New patients per month", v => Number((int)v))
            .Table([new("Month", 3), new("New patients", 1, true)], p.NewPatientsPerMonth.Select(m => new Row(Month(m.Year, m.Month), Number(m.Count))), empty: "Nobody was registered in the last 12 months.");
    }

    public static Report Revenue(DocumentContext x, RevenueReport r)
    {
        var report = For(x, "Collections overview")
            .KeyFigures(new("Collected, less refunds", x.Money(r.TotalRevenue), "since the first payment"), new("Outstanding balance", x.Money(r.OutstandingBalance), "on issued invoices"))
            .Note("Payments count on the day they were recorded, and refunds and reversals on the day they were approved. For one period, day by day, see the financial reports.");
        Months(report, x, r);
        return report.Table([new("Month", 3), new("Collected", 1.5, true)], r.RevenuePerMonth.Select(m => new Row(Month(m.Year, m.Month), x.Money(m.Revenue))),
                r.RevenuePerMonth.Count == 0 ? null : new("Total of these months", x.Money(r.RevenuePerMonth.Sum(m => m.Revenue))), "Nothing was collected in the last 12 months.")
            .Heading("By payment method, since the first payment")
            .Bars(r.ByPaymentMethod.Where(m => m.Amount > 0).Select(m => new Bar(ViewHelpers.Method(m.Label), m.Amount, FinanceDocuments.Share(m.Amount, r.TotalRevenue))))
            .Table([new("Method", 3), new("Collected", 1.5, true), new("Share", 1, true)],
                r.ByPaymentMethod.Select(m => new Row(ViewHelpers.Method(m.Label), x.Money(m.Amount), FinanceDocuments.Share(m.Amount, r.TotalRevenue))), new("Total", x.Money(r.TotalRevenue), ""));
    }

    public static Report Occupancy(DocumentContext x, BedOccupancyReport b) =>
        Wards(For(x, "Bed occupancy")
            .KeyFigures(new("Occupancy", Percent(b.OccupancyRate), Tone: b.OccupancyRate > AlmostFull ? Tone.Bad : Tone.Plain), new("Beds", Number(b.TotalBeds)),
                new("Occupied", Number(b.OccupiedBeds)), new("Available", Number(b.AvailableBeds), Tone: b.AvailableBeds <= 0 ? Tone.Bad : Tone.Good))
            .Heading("By ward"), b);

    public static Report Inventory(DocumentContext x, InventoryStatusReport i) =>
        Stock(For(x, "Inventory status")
            .KeyFigures(new("Active items", Number(i.TotalActiveItems)), new("At or below reorder level", Number(i.LowStockCount), Tone: i.LowStockCount > 0 ? Tone.Bad : Tone.Good),
                new("Out of stock", Number(i.LowStockItems.Count(s => s.CurrentStock <= 0)), Tone: i.LowStockItems.Any(s => s.CurrentStock <= 0) ? Tone.Bad : Tone.Good))
            .Heading("Items to reorder"), i);

    private static void Months(Report report, DocumentContext x, RevenueReport r) =>
        report.Heading("Collected by month").Columns(Filled(r.RevenuePerMonth.Select(m => (m.Year, m.Month, m.Revenue))),
            $"Collected per month, less refunds{(x.Issuer.Currency is { } currency ? $", in {currency}" : "")}", x.Money);

    private static Report Wards(Report report, BedOccupancyReport b)
    {
        var wards = b.ByWard.OrderByDescending(w => w.OccupancyRate).ThenBy(w => w.WardName).ToList();
        return report.Bars(wards.Select(w => new Bar(w.WardName, w.OccupancyRate, Percent(w.OccupancyRate))), 100)
            .Table([new("Ward", 3), new("Beds", 1, true), new("Occupied", 1, true), new("Available", 1, true), new("Occupancy", 1, true)],
                wards.Select(w => new Row(w.WardName, Number(w.TotalBeds), Number(w.OccupiedBeds),
                    new(Number(w.TotalBeds - w.OccupiedBeds), Tone: w.TotalBeds <= w.OccupiedBeds ? Tone.Bad : Tone.Plain), new(Percent(w.OccupancyRate), Bold: true))),
                new("Total", Number(b.TotalBeds), Number(b.OccupiedBeds), Number(b.AvailableBeds), Percent(b.OccupancyRate)), "There are no wards yet.");
    }

    private static Report Stock(Report report, InventoryStatusReport i) =>
        report.Table([new("Code", 1.1), new("Item", 3), new("Unit", 1), new("In stock", 1, true), new("Reorder level", 1.2, true), new("Status", 1.2)],
            i.LowStockItems.OrderBy(s => s.CurrentStock).ThenBy(s => s.Name).Select(s => new Row(s.Code, new(s.Name, Bold: true), s.Unit, new(Number(s.CurrentStock), Bold: true), Number(s.ReorderLevel),
                s.CurrentStock <= 0 ? new Cell("Out of stock", Bold: true, Tone: Tone.Bad) : "Low")), empty: "All items are above their reorder level.");

    private static string Month(int year, int month) => new DateOnly(year, month, 1).ToString("MMMM yyyy", CultureInfo.InvariantCulture);

    /// <summary>The months of a chart, with those in which nothing happened.</summary>
    private static IReadOnlyList<Bar> Filled(IEnumerable<(int Year, int Month, decimal Value)> months)
    {
        var known = months.ToDictionary(m => new DateOnly(m.Year, m.Month, 1), m => m.Value);
        if (known.Count == 0) return [];
        var bars = new List<Bar>();
        for (var month = known.Keys.Min(); month <= known.Keys.Max(); month = month.AddMonths(1))
            bars.Add(FinanceDocuments.Bar(month.ToString("MMM yy", CultureInfo.InvariantCulture), known.GetValueOrDefault(month)));
        return bars;
    }
}
