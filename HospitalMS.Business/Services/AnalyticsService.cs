using System.Linq.Expressions;
using HospitalMS.Business.Models;
using HospitalMS.Common.Time;
using HospitalMS.Data.Persistence;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace HospitalMS.Business.Services;

public sealed class AnalyticsService(HospitalDbContext dbContext, HospitalClock clock) : IAnalyticsService
{
    public async Task<DashboardSummary> GetDashboardSummaryAsync(CancellationToken cancellationToken = default)
    {
        // Days, weeks and months begin at midnight in the hospital.
        var today = clock.Today;
        var (todayStart, tomorrowStart) = clock.Day(today);
        var weekStart = clock.Day(today.AddDays(-(int)today.DayOfWeek)).FromUtc;
        var monthStart = clock.Day(new DateOnly(today.Year, today.Month, 1)).FromUtc;

        var totalPatients        = await dbContext.Patients.CountAsync(cancellationToken);
        var newPatientsThisMonth = await dbContext.Patients
            .CountAsync(p => p.CreatedAtUtc >= monthStart, cancellationToken);

        var appointmentsToday = await dbContext.Appointments
            .CountAsync(a => a.ScheduledAtUtc >= todayStart && a.ScheduledAtUtc < tomorrowStart, cancellationToken);
        var appointmentsThisWeek = await dbContext.Appointments
            .CountAsync(a => a.ScheduledAtUtc >= weekStart, cancellationToken);

        var totalBeds    = await dbContext.Beds.CountAsync(b => b.IsActive, cancellationToken);
        var occupiedBeds = await dbContext.BedAllocations.CountAsync(a => a.DischargedAtUtc == null, cancellationToken);
        var occupancyRate = totalBeds > 0 ? Math.Round((decimal)occupiedBeds / totalBeds * 100, 1) : 0m;

        var openMaintenance = await dbContext.MaintenanceRequests
            .CountAsync(m => m.Status == MaintenanceRequestStatus.Open
                          || m.Status == MaintenanceRequestStatus.InProgress, cancellationToken);

        var outstanding = await SumOutstandingAsync(cancellationToken);

        var lowStock = await dbContext.InventoryItems
            .CountAsync(i => i.IsActive && i.CurrentStock <= i.ReorderLevel, cancellationToken);

        return new DashboardSummary(
            totalPatients, newPatientsThisMonth,
            appointmentsToday, appointmentsThisWeek,
            occupiedBeds, totalBeds, occupancyRate,
            openMaintenance, outstanding, lowStock);
    }

    public async Task<PatientDemographicsReport> GetPatientDemographicsAsync(CancellationToken cancellationToken = default)
    {
        var now = clock.Now;
        var genders = await dbContext.Patients.GroupBy(p => p.Gender).Select(g => new { Gender = g.Key, Count = g.Count() }).ToListAsync(cancellationToken);
        var byGender = genders
            .GroupBy(g => string.IsNullOrWhiteSpace(g.Gender) ? "Unknown" : g.Gender)
            .Select(g => new LabelCount(g.Key, g.Sum(x => x.Count)))
            .OrderByDescending(x => x.Count).ThenBy(x => x.Label)
            .ToArray();

        var (under18, under35, under55, under75) = (Ages.BornAfter(18, now), Ages.BornAfter(35, now), Ages.BornAfter(55, now), Ages.BornAfter(75, now));
        var byAge = (await dbContext.Patients
                .GroupBy(p => p.DateOfBirth > under18 ? "0–17" : p.DateOfBirth > under35 ? "18–34" : p.DateOfBirth > under55 ? "35–54" : p.DateOfBirth > under75 ? "55–74" : "75+")
                .Select(g => new { Label = g.Key, Count = g.Count() }).ToListAsync(cancellationToken))
            .Select(g => new LabelCount(g.Label, g.Count))
            .OrderBy(x => x.Label)
            .ToArray();

        var newPerMonth = await CountByMonthAsync(dbContext.Patients.Select(p => p.CreatedAtUtc), cancellationToken);
        return new PatientDemographicsReport(genders.Sum(g => g.Count), byGender, byAge, newPerMonth);
    }

    public async Task<AppointmentReport> GetAppointmentReportAsync(
        DateTime? from = null, DateTime? to = null, CancellationToken cancellationToken = default)
    {
        var query = dbContext.Appointments.AsQueryable();
        if (from.HasValue) query = query.Where(a => a.ScheduledAtUtc >= from.Value);
        if (to.HasValue)   query = query.Where(a => a.ScheduledAtUtc <= to.Value);

        var statuses = await query.GroupBy(a => a.Status).Select(g => new { Status = g.Key, Count = g.Count() }).ToListAsync(cancellationToken);
        return new AppointmentReport(
            statuses.Sum(s => s.Count),
            [.. statuses.Select(s => new LabelCount(s.Status, s.Count)).OrderByDescending(x => x.Count).ThenBy(x => x.Label)],
            await CountByMonthAsync(query.Select(a => a.ScheduledAtUtc), cancellationToken));
    }

    public async Task<RevenueReport> GetRevenueReportAsync(CancellationToken cancellationToken = default)
    {
        // Refunds and reversals count on the day they were approved, as in the financial reports.
        var money = dbContext.Payments.Select(p => new { p.Amount, p.Method, At = p.PaidAtUtc })
            .Concat(dbContext.PaymentAdjustments.Select(a => new { a.Amount, a.Payment.Method, At = a.CreatedAtUtc }));

        var methods = await money.GroupBy(m => m.Method).Select(g => new { Method = g.Key, Amount = g.Sum(m => m.Amount) }).ToListAsync(cancellationToken);
        var starts = await MonthStartsAsync(money.Select(m => m.At), cancellationToken);
        var months = starts.Count == 0 ? [] : await money.Where(m => m.At >= starts[0].FromUtc)
            .GroupBy(MonthOf(money, m => m.At, starts)).Select(g => new { g.Key, Amount = g.Sum(m => m.Amount) }).ToListAsync(cancellationToken);

        return new RevenueReport(
            methods.Sum(m => m.Amount), await SumOutstandingAsync(cancellationToken),
            [.. months.OrderBy(m => m.Key).Select(m => new MonthlyRevenue(starts[m.Key].Month.Year, starts[m.Key].Month.Month, $"{starts[m.Key].Month:yyyy-MM}", m.Amount))],
            [.. methods.Select(m => new LabelAmount(m.Method, m.Amount)).OrderByDescending(x => x.Amount).ThenBy(x => x.Label)]);
    }

    /// <summary>What is still owed on issued invoices; money paid too much does not lower it.</summary>
    private Task<decimal> SumOutstandingAsync(CancellationToken cancellationToken) => dbContext.Invoices
        .Where(i => i.Status != InvoiceStatus.Paid && i.Status != InvoiceStatus.Voided && i.Status != InvoiceStatus.Draft)
        .Where(i => i.TotalAmount - i.CreditedAmount - i.PaidAmount > 0)
        .SumAsync(i => i.TotalAmount - i.CreditedAmount - i.PaidAmount, cancellationToken);

    private async Task<MonthlyCount[]> CountByMonthAsync(IQueryable<DateTime> times, CancellationToken cancellationToken)
    {
        var starts = await MonthStartsAsync(times, cancellationToken);
        if (starts.Count == 0) return [];
        var months = await times.Where(at => at >= starts[0].FromUtc)
            .GroupBy(MonthOf(times, at => at, starts)).Select(g => new { g.Key, Count = g.Count() }).ToListAsync(cancellationToken);
        return [.. months.OrderBy(m => m.Key).Select(m => new MonthlyCount(starts[m.Key].Month.Year, starts[m.Key].Month.Month, $"{starts[m.Key].Month:yyyy-MM}", m.Count))];
    }

    /// <summary>When the months of a report begin in the hospital: from eleven months ago to the last one with anything in it.</summary>
    private async Task<IReadOnlyList<(DateOnly Month, DateTime FromUtc)>> MonthStartsAsync(IQueryable<DateTime> times, CancellationToken cancellationToken)
    {
        if (await times.MaxAsync(at => (DateTime?)at, cancellationToken) is not { } last) return [];
        var (today, until) = (clock.Today, clock.LocalDate(last));
        var starts = new List<(DateOnly, DateTime)>();
        for (var month = new DateOnly(today.Year, today.Month, 1).AddMonths(-11); month <= until && starts.Count < 120; month = month.AddMonths(1)) // a mistyped year must not make thousands
            starts.Add((month, clock.Day(month).FromUtc));
        return starts;
    }

    /// <summary>
    /// Which of the months a time is in, as a condition that the database can group by. The boundaries come from the
    /// hospital's clock, so the database need not know its time zone.
    /// </summary>
    private static Expression<Func<T, int>> MonthOf<T>(IQueryable<T> _, Expression<Func<T, DateTime>> time, IReadOnlyList<(DateOnly Month, DateTime FromUtc)> starts)
    {
        Expression month = Expression.Constant(0);
        for (var i = 1; i < starts.Count; i++)
            month = Expression.Condition(Expression.GreaterThanOrEqual(time.Body, Expression.Constant(starts[i].FromUtc)), Expression.Constant(i), month);
        return Expression.Lambda<Func<T, int>>(month, time.Parameters);
    }

    public async Task<BedOccupancyReport> GetBedOccupancyReportAsync(CancellationToken cancellationToken = default)
    {
        var wards = await dbContext.Wards.Where(w => w.IsActive).Select(w => new
        {
            w.Id, w.Name,
            Total = w.Beds.Count(b => b.IsActive),
            Occupied = w.Beds.Count(b => b.IsActive && b.Allocations.Any(a => a.DischargedAtUtc == null))
        }).ToListAsync(cancellationToken);
        var rows = wards
            .Select(w => new WardOccupancyRow(w.Id, w.Name, w.Total, w.Occupied, w.Total > 0 ? Math.Round((decimal)w.Occupied / w.Total * 100, 1) : 0m))
            .ToArray();

        var totalBeds    = rows.Sum(r => r.TotalBeds);
        var occupiedBeds = rows.Sum(r => r.OccupiedBeds);
        var available    = totalBeds - occupiedBeds;
        var rate         = totalBeds > 0 ? Math.Round((decimal)occupiedBeds / totalBeds * 100, 1) : 0m;

        return new BedOccupancyReport(totalBeds, occupiedBeds, available, rate, rows);
    }

    public async Task<InventoryStatusReport> GetInventoryStatusReportAsync(CancellationToken cancellationToken = default)
    {
        var total = await dbContext.InventoryItems.CountAsync(i => i.IsActive, cancellationToken);
        var low = await dbContext.InventoryItems
            .Where(i => i.IsActive && i.CurrentStock <= i.ReorderLevel)
            .OrderBy(i => i.CurrentStock - i.ReorderLevel).ThenBy(i => i.Name)
            .Select(i => new LowStockItemSummary(i.Id, i.Code, i.Name, i.Unit, i.CurrentStock, i.ReorderLevel))
            .ToArrayAsync(cancellationToken);
        return new InventoryStatusReport(total, low.Length, low);
    }
}
