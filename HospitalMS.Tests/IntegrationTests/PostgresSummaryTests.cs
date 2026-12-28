using System.Text.Json;
using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using HospitalMS.Common.Time;
using HospitalMS.Data.Persistence;
using HospitalMS.Data.Persistence.Entities;
using HospitalMS.Tests.Performance;
using Microsoft.EntityFrameworkCore;

namespace HospitalMS.Tests.IntegrationTests;

/// <summary>Numbers that PostgreSQL adds up must be the numbers that adding up the records gives.</summary>
public sealed class PostgresSummaryTests : IAsyncLifetime
{
    private readonly PostgresDatabase _database = new();
    private readonly HospitalClock _clock = new(TimeZoneInfo.FindSystemTimeZoneById("Africa/Harare"), new FixedTime(DateTime.UtcNow));
    private HospitalDbContext _sql = null!, _memory = null!;
    private SyntheticHospital _hospital = null!;

    public async Task InitializeAsync()
    {
        await _database.InitializeAsync();
        if (PostgresDatabase.Server is null) return;
        _sql = _database.CreateContext();
        await _sql.Database.MigrateAsync();
        _hospital = new SyntheticHospital(new HospitalSize(Patients: 150, Staff: 25, Visits: 400, History: 20, Catalogue: 40));
        await _hospital.LoadAsync(_sql);
        await MakeUntidyAsync();
        _memory = new HospitalDbContext(new DbContextOptionsBuilder<HospitalDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        foreach (var type in _sql.Model.GetEntityTypes().Where(t => !t.IsOwned())) await (Task)Copier.MakeGenericMethod(type.ClrType).Invoke(null, [_sql, _memory])!;
        await _memory.SaveChangesAsync();
        _memory.ChangeTracker.Clear();
    }

    public async Task DisposeAsync()
    {
        if (_sql is not null) await _sql.DisposeAsync();
        if (_memory is not null) await _memory.DisposeAsync();
        await _database.DisposeAsync();
    }

    private static readonly System.Reflection.MethodInfo Copier = typeof(PostgresSummaryTests).GetMethod(nameof(CopyAsync), System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!;

    private static async Task CopyAsync<T>(HospitalDbContext from, HospitalDbContext to) where T : class => to.AddRange(await from.Set<T>().AsNoTracking().ToListAsync());

    /// <summary>Every status, missing values, and moments right beside the end of a month in the hospital.</summary>
    private async Task MakeUntidyAsync()
    {
        var random = new Random(7);
        T Any<T>(params T[] of) => of[random.Next(of.Length)];
        var today = _clock.Today;
        DateTime BesideMonthEnd() => _clock.Day(new DateOnly(today.Year, today.Month, 1).AddMonths(-random.Next(14))).FromUtc.AddMinutes(Any(-1, 0, 1, -60, 60));

        foreach (var p in await _sql.Patients.ToListAsync())
        {
            p.Gender = Any("Female", "Male", "Other");
            // On and beside the birthdays that divide the age groups.
            p.DateOfBirth = DateTime.UtcNow.Date.AddYears(-Any(0, 1, 17, 18, 30, 31, 50, 51, 65, 66, 90)).AddDays(Any(-1, 0, 1, 100));
        }
        foreach (var a in await _sql.Appointments.ToListAsync())
        {
            a.Status = Any(AppointmentStatus.Scheduled, AppointmentStatus.Confirmed, AppointmentStatus.Completed, AppointmentStatus.Cancelled, AppointmentStatus.NoShow);
            if (random.Next(3) == 0) a.ScheduledAtUtc = BesideMonthEnd();
            else if (random.Next(3) == 0) a.ScheduledAtUtc = _clock.UtcNow.AddHours(random.Next(1, 200));
        }
        foreach (var i in await _sql.Invoices.ToListAsync())
        {
            i.Status = Any(InvoiceStatus.Draft, InvoiceStatus.Voided, InvoiceStatus.Overdue, i.Status, i.Status, i.Status);
            if (random.Next(2) == 0) i.IssuedAtUtc = random.Next(8) == 0 ? null : BesideMonthEnd();
            // Payments are never changed, so these are more of them.
            if (random.Next(2) == 0) _sql.Add(new Payment { Id = Guid.NewGuid(), InvoiceId = i.Id, RecordedByUserId = _hospital.Accounts.Id, Amount = random.Next(1, 90), Method = Any(PaymentMethod.Cash, PaymentMethod.Card), PaidAtUtc = BesideMonthEnd() });
        }
        foreach (var item in await _sql.InventoryItems.ToListAsync()) (item.CurrentStock, item.IsActive) = (random.Next(0, 60), random.Next(6) > 0);
        foreach (var e in await _sql.EmployeeRecords.ToListAsync()) (e.Status, e.DepartmentId) = (Any(EmployeeStatus.Active, EmployeeStatus.OnLeave, EmployeeStatus.Terminated), random.Next(4) == 0 ? null : e.DepartmentId);
        foreach (var l in await _sql.LeaveRequests.ToListAsync()) l.Status = Any(LeaveRequestStatus.Pending, LeaveRequestStatus.Approved, LeaveRequestStatus.Rejected);
        foreach (var q in await _sql.QualityIncidents.ToListAsync())
            (q.Status, q.Severity) = (Any(QualityIncidentStatus.Open, QualityIncidentStatus.Closed, QualityIncidentStatus.Resolved), Any(QualityIncidentSeverity.Low, QualityIncidentSeverity.Critical));
        foreach (var u in await _sql.Users.ToListAsync()) u.IsActive = random.Next(5) > 0;

        var items = await _sql.InventoryItems.Select(i => i.Id).ToListAsync();
        foreach (var id in items.Take(25))
            for (var n = 0; n < 4; n++)
                _sql.Add(new StockTransaction
                {
                    Id = Guid.NewGuid(), ItemId = id, PerformedByUserId = _hospital.Admin.Id, Type = Any(StockTransactionType.Out, StockTransactionType.Out, StockTransactionType.In),
                    Quantity = Any(-5, -20, 30), TransactedAtUtc = _clock.UtcNow.AddDays(-Any(1, 29, 31, 80))
                });
        var patients = await _sql.Patients.Select(p => p.Id).ToListAsync();
        for (var w = 0; w < 3; w++)
        {
            var ward = _sql.Add(TestFixtures.CreateWard(name: $"Ward {w}")).Entity;
            for (var b = 0; b < 4 * w; b++) // the first ward has no beds
            {
                var bed = _sql.Add(TestFixtures.CreateBed(wardId: ward.Id, bedNumber: $"{w}-{b}")).Entity;
                bed.IsActive = b != 1;
                if (b % 3 == 0) _sql.Add(new BedAllocation { Id = Guid.NewGuid(), BedId = bed.Id, PatientId = patients[w * 10 + b], AdmittedByUserId = _hospital.Admin.Id, AdmittedAtUtc = _clock.UtcNow });
            }
        }
        await _sql.SaveChangesAsync();
        _sql.ChangeTracker.Clear();
    }

    private async Task AssertSameAsync(string what, Func<HospitalDbContext, Task<object>> ask)
    {
        var (sql, memory) = (JsonSerializer.Serialize(await ask(_sql)), JsonSerializer.Serialize(await ask(_memory)));
        Assert.True(sql.Length > 20, $"{what}: nothing to compare");
        Assert.True(sql == memory, $"{what}\nPostgreSQL: {sql}\nRecords:    {memory}");
    }

    [PostgresFact]
    public async Task ReportsAndDashboards_AgreeWithTheRecords()
    {
        await AssertSameAsync("dashboard", async db => await new AnalyticsService(db, _clock).GetDashboardSummaryAsync());
        await AssertSameAsync("patients", async db => await new AnalyticsService(db, _clock).GetPatientDemographicsAsync());
        await AssertSameAsync("appointments", async db => await new AnalyticsService(db, _clock).GetAppointmentReportAsync(null, null));
        await AssertSameAsync("revenue", async db => await new AnalyticsService(db, _clock).GetRevenueReportAsync());
        await AssertSameAsync("beds", async db => await new AnalyticsService(db, _clock).GetBedOccupancyReportAsync());
        await AssertSameAsync("stock", async db => await new AnalyticsService(db, _clock).GetInventoryStatusReportAsync());
        await AssertSameAsync("quality", async db => await new QualityService(db).GetSummaryAsync());
        await AssertSameAsync("people", async db => await new HRService(db, _clock).GetSummaryAsync());
        await AssertSameAsync("departments", async db => (await new HRService(db, _clock).GetDepartmentsAsync()).OrderBy(d => d.Id));
        await AssertSameAsync("categories", async db => await new InventoryService(db, _clock).GetAllCategoriesAsync());
    }

    [PostgresFact]
    public async Task Predictions_AgreeWithTheRecords()
    {
        await AssertSameAsync("readmissions", async db => (await new PredictiveAnalyticsService(db).GetReadmissionRisksAsync(1000)).OrderBy(r => r.PatientId));
        await AssertSameAsync("low stock", async db => (await new PredictiveAnalyticsService(db).GetLowStockPredictionsAsync()).OrderBy(r => r.ItemId));
        await AssertSameAsync("no-shows", async db => (await new PredictiveAnalyticsService(db).GetNoShowRisksAsync()).OrderBy(r => r.AppointmentId));
    }

    [PostgresFact]
    public async Task Counts_AreThoseOfTheLists()
    {
        var admin = new PatientRecordService(_sql, TestUser.Admin);
        var counts = (await admin.CountAsync(_hospital.Regular.Id))!;
        var list = new ListQuery(PatientId: _hospital.Regular.Id, PageSize: 1);
        Assert.Equal((await TestServices.Encounters(_sql).SearchAsync(list)).Total, counts.Encounters);
        Assert.Equal((await new BillingService(_sql).SearchInvoicesAsync(list)).Total, counts.Invoices);
        Assert.True(counts is { Appointments: >= 20, Prescriptions: >= 20, LabOrders: >= 10, Imaging: >= 5 });
        Assert.Null(await admin.CountAsync(Guid.NewGuid()));

        var seen = await _memory.ClinicalEncounters.Where(e => e.AttendingDoctorId == _hospital.Doctor.Id).Select(e => e.PatientId).ToListAsync();
        Assert.Equal(seen.Distinct().Count(), await TestServices.Encounters(_sql).CountPatientsSeenAsync(_hospital.Doctor.Id));
        Assert.Equal(seen.Count, (await TestServices.Encounters(_sql).SearchAsync(new ListQuery(), _hospital.Doctor.Id)).Total);
    }
}
