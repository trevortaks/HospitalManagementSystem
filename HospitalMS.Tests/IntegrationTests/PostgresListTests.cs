using HospitalMS.Business.Models;
using HospitalMS.Business.Repositories;
using HospitalMS.Business.Services;
using HospitalMS.Common.Constants;
using HospitalMS.Data.Persistence;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace HospitalMS.Tests.IntegrationTests;

/// <summary>The long lists on PostgreSQL: only there does it show whether a search or an order can be translated.</summary>
public sealed class PostgresListTests : WebWorkflow
{
    private delegate Task<PagedResult<Guid>> Search(ListQuery query);

    private Patient _jane = null!;
    private User _doctor = null!;
    private InventoryCategory _category = null!;
    private InventoryItem _item = null!;

    public override async Task InitializeAsync()
    {
        if (PostgresDatabase.Server is null) return;
        await base.InitializeAsync();
        _doctor = await AddStaffAsync("dr.banda", UserRoles.Doctor);
        _jane = TestFixtures.CreatePatient(firstName: "Jane");
        (_jane.LastName, _jane.Email) = ("Aaron", "jane.a@example.com");
        await AddAsync(_jane);
        var medication = await AddAsync(TestFixtures.CreateMedication());
        var panel = await AddAsync(TestFixtures.CreateLabOrderPanel());
        var supplier = await AddAsync(TestFixtures.CreateSupplier());
        _category = await AddAsync(TestFixtures.CreateInventoryCategory());
        _item = await AddAsync(new InventoryItem { CategoryId = (await AddAsync(new InventoryCategory { Name = "Other" })).Id, Code = "HIST", Name = "With a history" });
        await using var context = CreateContext();
        // The same time and status for all, so only the tie-breaker keeps the pages apart.
        var at = new DateTime(2027, 1, 4, 9, 0, 0, DateTimeKind.Utc);
        for (var i = 0; i < 7; i++)
        {
            var patient = i == 0 ? _jane : TestFixtures.CreatePatient(firstName: "Common");
            if (i > 0) context.Add(patient);
            var encounter = TestFixtures.CreateEncounter(patientId: patient.Id, attendingDoctorId: _doctor.Id);
            (encounter.StartedAtUtc, encounter.IsClosed) = (at, i > 4);
            var prescription = TestFixtures.CreatePrescription(encounterId: encounter.Id, patientId: patient.Id, prescribedByUserId: _doctor.Id, medicationId: medication.Id);
            prescription.PrescribedAtUtc = at;
            var lab = TestFixtures.CreateLabOrder(encounterId: encounter.Id, patientId: patient.Id, orderedByUserId: _doctor.Id, panelId: panel.Id);
            lab.OrderedAtUtc = at;
            var imaging = TestFixtures.CreateImagingRequest(encounterId: encounter.Id, patientId: patient.Id, requestedByUserId: _doctor.Id);
            imaging.RequestedAtUtc = at;
            var invoice = TestFixtures.CreateInvoice(patientId: patient.Id, createdByUserId: _doctor.Id);
            (invoice.CreatedAtUtc, invoice.InvoiceNumber) = (at, $"INV-T{i}");
            var order = TestFixtures.CreatePurchaseOrder(supplierId: supplier.Id, orderedByUserId: _doctor.Id);
            (order.CreatedAtUtc, order.OrderNumber) = (at, $"PO-T{i}");
            context.AddRange(encounter, prescription, lab, imaging, invoice, order);
            AddThings(context, i, patient, at);
        }
        await context.SaveChangesAsync();
    }

    /// <summary>One of everything else that has a list. "aaron jane" finds the first of each.</summary>
    private void AddThings(HospitalDbContext context, int i, Patient patient, DateTime at)
    {
        var name = i == 0 ? "Aaron Jane" : "Common";
        var staff = TestFixtures.CreateUser(username: $"nurse{i}", role: UserRoles.Nurse);
        (staff.FirstName, staff.LastName, staff.CreatedAtUtc, staff.IsActive) = (name, "Moyo", at, i < 5);
        var employee = new EmployeeRecord { UserId = staff.Id, EmployeeNumber = $"E-T{i}", JobTitle = name, HiredAtUtc = at };
        var leave = new LeaveRequest { EmployeeRecordId = employee.Id, StartDate = at, EndDate = at, RequestedAtUtc = at };
        var item = new InventoryItem { CategoryId = _category.Id, Code = $"IT{i}", Name = name, CurrentStock = i == 0 ? 1 : 50, ReorderLevel = 5, IsActive = i < 5 };
        // All of these on one item: its history is a list as well.
        var movement = new StockTransaction { ItemId = _item.Id, Quantity = 1, Notes = name, PerformedByUserId = _doctor.Id, TransactedAtUtc = at };
        var equipment = new Equipment { Code = $"EQ{i}", Name = name, EquipmentType = "Monitor" };
        if (i < 6) context.AddRange(new Medication { GenericName = name, Form = "Syrup", IsActive = i < 5 }, new Supplier { Name = name, IsActive = i < 5 }); // and the ones used above
        context.AddRange(staff, employee, leave, item, movement, equipment,
            new ChargeItem { Code = $"CH{i}", Description = name, UnitPrice = 5, IsActive = i < 5 },
            new MaintenanceRequest { Title = name, Description = "Checked", EquipmentId = equipment.Id, RequestedByUserId = _doctor.Id, RequestedAtUtc = at },
            new QualityIncident { Title = name, Description = "Looked into", ReportedByUserId = _doctor.Id, OccurredAtUtc = at, ReportedAtUtc = at, Severity = i == 0 ? QualityIncidentSeverity.High : QualityIncidentSeverity.Low },
            new PatientFeedback { PatientId = patient.Id, OverallRating = 4, SubmittedAtUtc = at });
    }

    public override async Task DisposeAsync() { if (PostgresDatabase.Server is not null) await base.DisposeAsync(); }

    private Dictionary<string, (Search Search, string[] Sorts)> Lists()
    {
        static Search Of<T>(Func<ListQuery, Task<PagedResult<T>>> search, Func<T, Guid> id) => async query =>
        {
            var page = await search(query);
            return new([.. page.Items.Select(id)], page.Total, page.Page, page.PageSize);
        };
        return new()
        {
            ["patients"] = (Of(q => new PatientService(new EfRepository<Patient>(CreateContext()), CreateContext()).GetPageAsync(q), p => p.Id),
                ["name", "born", "email", "mrn", "registered"]),
            ["encounters"] = (Of(q => TestServices.Encounters(CreateContext()).SearchAsync(q), e => e.Id), ["patient", "doctor", "type", "status", "started"]),
            ["prescriptions"] = (Of(q => Service<IPrescriptionService>().SearchAsync(q), p => p.Id), ["patient", "medication", "doctor", "status", "date"]),
            ["lab orders"] = (Of(q => Service<ILabService>().SearchOrdersAsync(q), o => o.Id), ["patient", "panel", "doctor", "priority", "status", "date"]),
            ["imaging"] = (Of(q => Service<IImagingService>().SearchAsync(q), r => r.Id), ["patient", "modality", "bodypart", "doctor", "priority", "status", "date"]),
            ["invoices"] = (Of(q => Service<IBillingService>().SearchInvoicesAsync(q), i => i.Id), ["number", "patient", "total", "paid", "due", "status", "date"]),
            ["purchase orders"] = (Of(q => Service<ISupplyChainService>().SearchPurchaseOrdersAsync(q), o => o.Id), ["number", "supplier", "status", "expected", "date"]),
            ["nurses"] = (Of(q => Service<IUserService>().GetPageAsync(q, UserRoles.Nurse), u => u.Id), ["username", "email", "specialization", "status", "created"]),
            ["employees"] = (Of(q => Service<IHRService>().SearchEmployeesAsync(q), e => e.Id), ["number", "username", "job", "department", "status", "hired"]),
            ["leave"] = (Of(q => Service<IHRService>().SearchLeaveRequestsAsync(q), l => l.Id), ["employee", "type", "from", "status", "requested"]),
            ["medications"] = (Of(q => Service<IMedicationService>().SearchAsync(q), m => m.Id), ["name", "brand", "form", "status"]),
            ["stock items"] = (Of(q => Service<IInventoryService>().SearchItemsAsync(q, _category.Id), i => i.Id), ["code", "name", "category", "stock", "cost", "status"]),
            ["suppliers"] = (Of(q => Service<ISupplyChainService>().SearchSuppliersAsync(q), s => s.Id), ["name", "contact", "status"]),
            ["charge items"] = (Of(q => Service<IBillingService>().SearchChargeItemsAsync(q), c => c.Id), ["code", "description", "category", "price", "status"]),
            ["equipment"] = (Of(q => Service<IFacilitiesService>().SearchEquipmentAsync(q), e => e.Id), ["code", "name", "type", "status", "due"]),
            ["maintenance"] = (Of(q => Service<IFacilitiesService>().SearchRequestsAsync(q), r => r.Id), ["title", "type", "status", "requested"]),
            ["incidents"] = (Of(q => Service<IQualityService>().SearchIncidentsAsync(q), i => i.Id), ["title", "type", "status", "occurred"]),
            ["feedback"] = (Of(q => Service<IQualityService>().SearchFeedbackAsync(q), f => f.Id), ["patient", "overall", "submitted"])
        };
    }

    [PostgresFact]
    public async Task EveryOrder_ShowsEachRowOnce_AcrossThePages()
    {
        foreach (var (name, (search, sorts)) in Lists())
            foreach (var sort in sorts.Append("no such column"))
                foreach (var desc in new[] { false, true })
                {
                    var seen = new List<Guid>();
                    for (var number = 1; number <= 3; number++)
                    {
                        var page = await search(new ListQuery(Sort: sort, Desc: desc, Page: number, PageSize: 3));
                        Assert.Equal((7, number), (page.Total, page.Page));
                        seen.AddRange(page.Items);
                    }
                    Assert.True(seen.Count == 7 && seen.Distinct().Count() == 7, $"{name} by {sort}: rows are missing or shown twice");
                }
    }

    [PostgresFact]
    public async Task Search_NeedsEveryWord_AndPagesStayInRange()
    {
        foreach (var (name, (search, _)) in Lists())
        {
            // The last page there is, not an empty one; and never the whole table.
            var last = await search(new ListQuery(Page: 99, PageSize: 3));
            Assert.Equal((3, 1), (last.Page, last.Items.Count));
            Assert.Equal((1, 1), ((await search(new ListQuery(Page: -5, PageSize: -5))).Page, (await search(new ListQuery(PageSize: 0))).Items.Count));
            Assert.Equal(100, (await search(new ListQuery(PageSize: 100_000))).PageSize);

            // % and _ are ordinary letters, not wildcards.
            Assert.Equal(0, (await search(new ListQuery(Text: "%"))).Total);
            var found = await search(new ListQuery(Text: name == "purchase orders" ? "po-t3" : " aaron  JANE "));
            Assert.True(found.Total == 1, $"{name}: {found.Total} found");
            if (name != "purchase orders") Assert.Equal(0, (await search(new ListQuery(Text: "jane common"))).Total);
        }
    }

    [PostgresFact]
    public async Task Lists_NarrowDown_ByStatusAndPatient()
    {
        var lists = Lists();
        Assert.Equal(5, (await lists["encounters"].Search(new ListQuery(Status: EncounterState.Open))).Total);
        Assert.Equal(2, (await lists["encounters"].Search(new ListQuery(Status: EncounterState.Closed))).Total);
        Assert.Equal(0, (await lists["lab orders"].Search(new ListQuery(Status: LabOrderStatus.Cancelled))).Total);
        foreach (var name in new[] { "encounters", "prescriptions", "lab orders", "imaging", "invoices" })
            Assert.Equal(1, (await lists[name].Search(new ListQuery(PatientId: _jane.Id))).Total);
        Assert.Equal(1, (await lists["patients"].Search(new ListQuery(Text: "jane.a@example"))).Total);

        var byName = await lists["patients"].Search(new ListQuery(PageSize: 1));
        Assert.Equal(_jane.Id, byName.Items[0]);
        Assert.NotEqual(_jane.Id, (await lists["patients"].Search(new ListQuery(Sort: "name", Desc: true, PageSize: 1))).Items[0]);
    }

    [PostgresFact]
    public async Task OtherLists_NarrowDown_ByWhatTheyOffer()
    {
        var lists = Lists();
        foreach (var name in new[] { "nurses", "stock items", "charge items" }) Assert.Equal(5, (await lists[name].Search(new ListQuery(Status: ActiveState.Active))).Total);
        foreach (var name in new[] { "nurses", "stock items", "charge items", "medications", "suppliers" })
            Assert.Equal(name is "medications" or "suppliers" ? 1 : 2, (await lists[name].Search(new ListQuery(Status: ActiveState.Inactive))).Total);
        Assert.Equal(1, (await Service<IInventoryService>().SearchItemsAsync(new ListQuery(), _category.Id, lowStockOnly: true)).Total);
        Assert.Equal(1, (await Service<IQualityService>().SearchIncidentsAsync(new ListQuery(), QualityIncidentSeverity.High)).Total);
        Assert.Equal(1, (await Service<IUserService>().GetPageAsync(new ListQuery(), UserRoles.Doctor)).Total);
        Assert.Equal(0, (await Service<IEncounterService>().SearchAsync(new ListQuery(), Guid.NewGuid())).Total);

        // Whoever left is not offered for leave; everyone here has a record except the doctor.
        await using (var context = CreateContext())
            await context.EmployeeRecords.Where(e => e.EmployeeNumber == "E-T0").ExecuteUpdateAsync(s => s.SetProperty(e => e.Status, EmployeeStatus.Terminated));
        Assert.Equal(6, (await lists["employees"].Search(new ListQuery(Status: EmployeeFilter.Current))).Total);
        Assert.Equal(_doctor.Id, Assert.Single(await Service<IHRService>().GetStaffWithoutRecordAsync()).Id);

        // The history of an item has pages too.
        var seen = new List<Guid>();
        for (var page = 1; page <= 3; page++) seen.AddRange((await Service<IInventoryService>().SearchTransactionsAsync(_item.Id, new ListQuery(Page: page, PageSize: 3))).Items.Select(t => t.Id));
        Assert.Equal(7, seen.Distinct().Count());
    }

    [PostgresFact]
    public async Task Pages_KeepTheSearch_AndTheAuditLogGoesByHospitalDays()
    {
        await AddStaffAsync("boss", UserRoles.Admin);
        var boss = await SignInAsync("boss");
        for (var i = 0; i < 30; i++) await AddAsync(TestFixtures.CreatePatient(firstName: "Many"));

        var page = await boss.OpenAsync("/patients?text=many&sort=mrn&desc=true");
        Assert.Contains("1–25 of <strong>30</strong> patients", page);
        Assert.Contains("href=\"/patients?text=many&sort=mrn&desc=true&page=2\"", page);
        Assert.Contains("aria-sort=\"descending\"", page);
        Assert.DoesNotContain("Aaron", page);
        Assert.Contains("26–30 of", await boss.OpenAsync("/patients?text=many&page=2"));
        Assert.Contains("No patients match", await boss.OpenAsync("/patients?text=nobody"));

        foreach (var url in new[]
                 {
                     "/encounters?status=Open&sort=doctor", "/lab/orders?text=jane", "/imaging?sort=bodypart", "/prescriptions?page=2", "/prescriptions/queue",
                     "/billing/invoices?status=Draft&sort=total&desc=true", "/supply-chain/purchase-orders?text=po-t1", "/dashboard", "/encounters/create"
                 })
            await boss.OpenAsync(url);

        await using (var context = CreateContext())
        {
            context.Add(new AuditEntry { EntityType = "Patient", Action = "Viewed", PerformedByUsername = "ghost", PerformedAtUtc = new(2027, 1, 4, 23, 59, 59, DateTimeKind.Utc) });
            await context.SaveChangesAsync();
        }
        Assert.Contains("ghost", await boss.OpenAsync("/audit?from=2027-01-04&to=2027-01-04"));
        Assert.Contains("of <strong>1</strong> entry", await boss.OpenAsync("/audit?user=GHOST&action=Viewed"));
        Assert.Contains("No audit entries match", await boss.OpenAsync("/audit?from=2027-01-05&user=ghost"));
    }

    [PostgresFact]
    public async Task Documents_NameThePatientAndWhoSigned_AndLeaveInternalNotesOut()
    {
        LabOrder lab;
        ImagingRequest imaging;
        Prescription prescription;
        await using (var context = CreateContext())
        {
            lab = await context.LabOrders.Include(o => o.Encounter).SingleAsync(o => o.PatientId == _jane.Id);
            (lab.Notes, lab.Encounter.Examination, lab.Encounter.Assessment) = ("internal lab note", "internal examination", "Migraine");
            imaging = await context.ImagingRequests.SingleAsync(r => r.PatientId == _jane.Id);
            prescription = await context.Prescriptions.SingleAsync(p => p.PatientId == _jane.Id);
            var result = TestFixtures.CreateLabResult(orderId: lab.Id, recordedByUserId: _doctor.Id);
            result.Flag = LabResultFlag.CriticalLow;
            context.Add(result);
            await context.SaveChangesAsync();
        }
        var doctor = await SignInAsync("dr.banda");
        var born = $"born {_jane.DateOfBirth:d MMM yyyy}";

        var report = await doctor.OpenAsync($"/lab/orders/{lab.Id}/report");
        Assert.Contains("Jane Aaron", report);
        Assert.Contains(born, report);
        Assert.Contains("Critically low", report);
        Assert.DoesNotContain("internal lab note", report);

        var summary = await doctor.OpenAsync($"/encounters/{lab.EncounterId}/summary");
        Assert.Contains("Migraine", summary);
        Assert.Contains("Not finished yet", summary);
        Assert.DoesNotContain("internal examination", summary);

        var paper = await doctor.OpenAsync($"/prescriptions/{prescription.Id}/print");
        Assert.Contains(born, paper);
        Assert.DoesNotContain("not valid for dispensing", paper);
        await using (var context = CreateContext())
            await context.Prescriptions.Where(p => p.Id == prescription.Id).ExecuteUpdateAsync(p => p.SetProperty(x => x.Status, PrescriptionStatus.Cancelled));
        Assert.Contains("not valid for dispensing", await doctor.OpenAsync($"/prescriptions/{prescription.Id}/print"));

        // Nothing to print before there is a report.
        Assert.Equal(System.Net.HttpStatusCode.NotFound, await doctor.StatusAsync($"/imaging/{imaging.Id}/report"));
        await AddAsync(TestFixtures.CreateImagingReport(requestId: imaging.Id, radiologyUserId: _doctor.Id));
        Assert.Contains("Reported by", await doctor.OpenAsync($"/imaging/{imaging.Id}/report"));

        // The same as documents.
        Assert.Contains("Critically low", await ReadPdfAsync(doctor, $"/lab/orders/{lab.Id}/report/pdf"));
        Assert.Contains("Migraine", await ReadPdfAsync(doctor, $"/encounters/{lab.EncounterId}/summary/pdf"));
        Assert.Contains("not valid for dispensing", await ReadPdfAsync(doctor, $"/prescriptions/{prescription.Id}/pdf"));
        Assert.Contains("Reported by", await ReadPdfAsync(doctor, $"/imaging/{imaging.Id}/report/pdf"));

        // The bell: the doctor's own work, and for a patient only what happened to them.
        Assert.Contains("data-attention-total", await doctor.OpenAsync("/attention"));
        var (_, patient) = await AddPatientAccountAsync("jane.account", "Jill");
        var bell = await patient.OpenAsync("/attention");
        Assert.Contains("Your notifications", bell);
        Assert.Contains("data-attention-total=\"0\"", bell);
        Assert.DoesNotContain("Waiting for you", bell);
        foreach (var url in new[] { $"/lab/orders/{lab.Id}/report", $"/encounters/{lab.EncounterId}/summary", $"/prescriptions/{prescription.Id}/print", $"/imaging/{imaging.Id}/report",
                     $"/lab/orders/{lab.Id}/report/pdf", $"/encounters/{lab.EncounterId}/summary/pdf", $"/prescriptions/{prescription.Id}/pdf", $"/imaging/{imaging.Id}/report/pdf" })
            Assert.Equal(System.Net.HttpStatusCode.Forbidden, await patient.StatusAsync(url));
    }
}
