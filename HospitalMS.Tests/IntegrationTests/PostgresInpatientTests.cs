using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Constants;
using HospitalMS.Common.Time;
using HospitalMS.Data.Extensions;
using HospitalMS.Data.Persistence;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace HospitalMS.Tests.IntegrationTests;

/// <summary>A stay in the hospital from admission to leaving, with its nights and its medication, whoever clicks at the same moment.</summary>
public sealed class PostgresInpatientTests : IAsyncLifetime
{
    private static readonly TimeZoneInfo Harare = TimeZoneInfo.FindSystemTimeZoneById("Africa/Harare"); // UTC+2, no summer time
    private static HospitalClock At(string local) =>
        new(Harare, new FixedTime(DateTime.SpecifyKind(DateTime.Parse(local, System.Globalization.CultureInfo.InvariantCulture), DateTimeKind.Utc).AddHours(-2)));
    private static DateTime Utc(string local) => At(local).UtcNow;

    private readonly PostgresDatabase _database = new();
    private readonly User _doctor = TestFixtures.CreateUser(username: "doc", role: UserRoles.Doctor);
    private readonly User _nurse = TestFixtures.CreateUser(username: "nurse", role: UserRoles.Nurse);
    private readonly Patient _patient = TestFixtures.CreatePatient();
    private readonly Patient _other = TestFixtures.CreatePatient(firstName: "Other");
    private readonly Medication _medication = TestFixtures.CreateMedication();
    private readonly Ward _general = TestFixtures.CreateWard(name: "Ward 1", wardType: WardType.General);
    private readonly Ward _icu = TestFixtures.CreateWard(name: "ICU", wardType: WardType.ICU);
    private Bed _bed = null!, _second = null!, _icuBed = null!;

    private ICurrentUser Doctor => new TestUser(_doctor.Id, UserRoles.Doctor);
    private ICurrentUser Nurse => new TestUser(_nurse.Id, UserRoles.Nurse);

    public async Task InitializeAsync()
    {
        await _database.InitializeAsync();
        if (PostgresDatabase.Server is null) return;
        await using var services = new ServiceCollection().AddLogging().AddScoped(_ => _database.CreateContext()).BuildServiceProvider();
        await services.InitializeHospitalDatabaseAsync();
        await AddAsync(_doctor, _nurse, _patient, _other, _medication, _general, _icu);
        _bed = TestFixtures.CreateBed(wardId: _general.Id, bedNumber: "1");
        _second = TestFixtures.CreateBed(wardId: _general.Id, bedNumber: "2");
        _icuBed = TestFixtures.CreateBed(wardId: _icu.Id, bedNumber: "I1", bedType: BedType.ICU);
        await AddAsync(_bed, _second, _icuBed);
    }

    public Task DisposeAsync() => _database.DisposeAsync();

    private async Task AddAsync(params object[] entities)
    {
        await using var context = _database.CreateContext();
        context.AddRange(entities);
        await context.SaveChangesAsync();
    }

    private async Task<T> ReadAsync<T>(Func<HospitalDbContext, Task<T>> action)
    {
        await using var context = _database.CreateContext();
        return await action(context);
    }

    private async Task<T> StayAsync<T>(string at, ICurrentUser user, Func<AdmissionService, Task<T>> action)
    {
        await using var context = _database.CreateContext();
        return await action(new AdmissionService(context, new BedManagementService(context, At(at)), At(at), user));
    }

    private Task StayAsync(string at, ICurrentUser user, Func<AdmissionService, Task> action) =>
        StayAsync(at, user, async s => { await action(s); return 0; });

    private async Task<T> RoundAsync<T>(string at, ICurrentUser user, Func<MedicationRoundService, Task<T>> action)
    {
        await using var context = _database.CreateContext();
        return await action(new MedicationRoundService(context, At(at), user));
    }

    private Task RoundAsync(string at, ICurrentUser user, Func<MedicationRoundService, Task> action) =>
        RoundAsync(at, user, async s => { await action(s); return 0; });

    private Task<Guid> AdmitAsync(string at, Guid? patientId = null, Guid? bedId = null) =>
        StayAsync(at, Nurse, s => s.AdmitAsync(new AdmitPatientRequest(patientId ?? _patient.Id, bedId ?? _bed.Id, _doctor.Id, "Pneumonia")));

    private async Task SummaryAsync(string at, Guid id, bool approve, string? course = "Antibiotics, recovered.")
    {
        var version = (await StayAsync(at, Doctor, s => s.GetAsync(id)))!.Version;
        await StayAsync(at, Doctor, s => s.SaveSummaryAsync(id, new DischargeSummaryRequest("Home", "Pneumonia", course, null, null, null, version, approve)));
    }

    private async Task SetNightPricesAsync()
    {
        var general = TestFixtures.CreateChargeItem(code: "BED", description: "Bed", unitPrice: 30);
        var icu = TestFixtures.CreateChargeItem(code: "BED-ICU", description: "Intensive care", unitPrice: 200);
        await AddAsync(general, icu);
        await AddAsync(new AutomaticPrice { Source = ChargeSource.Accommodation, SourceKey = WardType.General, ChargeItemId = general.Id },
            new AutomaticPrice { Source = ChargeSource.Accommodation, SourceKey = WardType.ICU, ChargeItemId = icu.Id });
    }

    private Task<List<string>> LinesAsync() => ReadAsync(async c => (await c.InvoiceLineItems.AsNoTracking().Include(l => l.Invoice).ToListAsync())
        .Select(l => $"{l.Invoice.Status} {l.Quantity} x {l.UnitPrice:0}").Order(StringComparer.Ordinal).ToList());

    private static async Task<int> CountSuccessesAsync(IEnumerable<Func<Task>> actions) =>
        (await Task.WhenAll(actions.Select(async action =>
        {
            try { await action(); return true; }
            catch (InvalidOperationException) { return false; }
        }))).Count(ok => ok);

    [PostgresFact]
    public async Task AStay_GoesFromAdmission_ToTheDoctorsApproval_ToTheNurse()
    {
        var id = await AdmitAsync("2027-01-04 10:00");
        await Assert.ThrowsAsync<InvalidOperationException>(() => StayAsync("2027-01-05 09:00", Nurse, s => s.RecordLeftAsync(id)));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => StayAsync("2027-01-05 09:00", Nurse, s => s.WithdrawApprovalAsync(id)));
        await StayAsync("2027-01-05 08:00", Nurse, s => s.AddNoteAsync(id, new AddAdmissionNoteRequest("Slept well")));
        await StayAsync("2027-01-05 09:00", Doctor, s => s.AddNoteAsync(id, new AddAdmissionNoteRequest("Lungs clear")));
        await Assert.ThrowsAsync<ArgumentException>(() => SummaryAsync("2027-01-06 09:00", id, approve: true, course: null));
        await SummaryAsync("2027-01-06 09:00", id, approve: true);
        await Assert.ThrowsAsync<InvalidOperationException>(() => SummaryAsync("2027-01-06 09:10", id, approve: false));

        // The encounter follows the stay and cannot be closed around it.
        var encounter = (await StayAsync("2027-01-06 09:10", Doctor, s => s.GetAsync(id)))!.EncounterId;
        await Assert.ThrowsAsync<InvalidOperationException>(() => ReadAsync(c => TestServices.Encounters(c, At("2027-01-06 09:10"), Doctor).CloseAsync(encounter)));

        Assert.Equal(1, await CountSuccessesAsync(Enumerable.Repeat<Func<Task>>(() => StayAsync("2027-01-06 11:00", Nurse, s => s.RecordLeftAsync(id)), 4)));
        var stay = (await StayAsync("2027-01-10 11:00", Doctor, s => s.GetAsync(id)))!;
        Assert.Equal((AdmissionStatus.Discharged, 2, Utc("2027-01-06 11:00")), (stay.Status, stay.Nights, stay.LeftAtUtc!.Value));
        Assert.Equal([AdmissionNoteKind.WardRound, AdmissionNoteKind.Nursing], stay.Notes.Select(n => n.Kind));
        Assert.True(await ReadAsync(c => c.ClinicalEncounters.Where(e => e.Id == encounter).Select(e => e.IsClosed).SingleAsync()));
        Assert.Equal(BedStatus.Cleaning, await ReadAsync(c => c.Beds.Where(b => b.Id == _bed.Id).Select(b => b.Status).SingleAsync()));
        await Assert.ThrowsAsync<InvalidOperationException>(() => StayAsync("2027-01-07 08:00", Nurse, s => s.AddNoteAsync(id, new AddAdmissionNoteRequest("Late"))));
        Assert.Equal(1, (await StayAsync("2027-01-10 11:00", Nurse, s => s.GetPastAsync("doe " + _patient.MedicalRecordNumber.ToLowerInvariant(), 1))).Total);
        Assert.Equal(0, await ReadAsync(c => c.VisitCharges.CountAsync())); // no prices, no charges
    }

    [PostgresFact]
    public async Task ABedTakesOnePatient_AndAPatientOneBed()
    {
        Assert.Equal(1, await CountSuccessesAsync(
        [
            () => AdmitAsync("2027-01-04 10:00", _patient.Id), () => AdmitAsync("2027-01-04 10:00", _patient.Id, _second.Id),
            () => AdmitAsync("2027-01-04 10:00", _patient.Id, _icuBed.Id)
        ]));
        var taken = await ReadAsync(c => c.BedAllocations.Select(a => a.BedId).SingleAsync());
        await Assert.ThrowsAsync<InvalidOperationException>(() => AdmitAsync("2027-01-04 10:00", _other.Id, taken));
        Assert.Equal(1, await ReadAsync(c => c.Admissions.CountAsync())); // the refused one left nothing behind
        Assert.Equal(1, await ReadAsync(c => c.ClinicalEncounters.CountAsync()));
        await Assert.ThrowsAsync<InvalidOperationException>(() => ReadAsync(c => new BedManagementService(c).UpdateBedStatusAsync(taken, BedStatus.Available)));
        await Assert.ThrowsAsync<InvalidOperationException>(() => ReadAsync(c => new BedManagementService(c).ToggleBedActiveAsync(taken)));
        await Assert.ThrowsAsync<ArgumentException>(() => ReadAsync(c => new BedManagementService(c).UpdateBedStatusAsync(_icuBed.Id, "Broken")));
    }

    [PostgresFact]
    public async Task Nights_AreChargedToTheWardAtMidnight_AndOnlyOnce()
    {
        await SetNightPricesAsync();
        var id = await AdmitAsync("2027-01-04 23:30");                                       // night 1 on the ward
        await StayAsync("2027-01-05 08:00", Nurse, s => s.TransferAsync(id, new TransferPatientRequest(_icuBed.Id, "Worse"))); // 2 and 3 in the ICU
        await StayAsync("2027-01-07 08:00", Nurse, s => s.TransferAsync(id, new TransferPatientRequest(_second.Id, null)));   // 4 on the ward
        Assert.Empty(await LinesAsync());

        await SummaryAsync("2027-01-08 09:00", id, approve: true);
        Assert.Equal(["Draft 2 x 200", "Draft 2 x 30"], await LinesAsync());
        Assert.Equal(460, (await StayAsync("2027-01-08 09:00", Nurse, s => s.GetAsync(id)))!.Bill.Drafts);

        // Accounts issue the bill, but the patient stays one night more: only that night is added, on a new draft.
        var invoice = await ReadAsync(c => c.Invoices.Select(i => i.Id).SingleAsync());
        await ReadAsync(c => new BillingService(c).IssueInvoiceAsync(invoice));
        await StayAsync("2027-01-08 10:00", Doctor, s => s.WithdrawApprovalAsync(id));
        await SummaryAsync("2027-01-08 20:00", id, approve: true);
        await StayAsync("2027-01-09 07:00", Nurse, s => s.RecordLeftAsync(id));
        Assert.Equal(["Draft 1 x 30", "Issued 2 x 200", "Issued 2 x 30"], await LinesAsync());
        var stay = (await StayAsync("2027-01-09 08:00", Nurse, s => s.GetAsync(id)))!;
        Assert.Equal((5, 30m, 460m), (stay.Nights, stay.Bill.Drafts, stay.Bill.Unpaid));
        Assert.Equal(["1", "I1", "2"], stay.Beds.Select(b => b.BedNumber));
    }

    [PostgresFact]
    public async Task AStayWithoutANight_CountsAsOne_AlsoWhenItBecomesOne()
    {
        await SetNightPricesAsync();
        var id = await AdmitAsync("2027-01-04 09:00");
        await SummaryAsync("2027-01-04 17:00", id, approve: true);
        Assert.Equal(["Draft 1 x 30"], await LinesAsync());
        await StayAsync("2027-01-05 07:00", Nurse, s => s.RecordLeftAsync(id)); // left after midnight after all
        Assert.Equal(["Draft 1 x 30"], await LinesAsync());
    }

    [PostgresFact]
    public async Task APatientWhoAlreadyHadABed_GetsAStay()
    {
        var old = TestFixtures.CreateEncounter(patientId: _patient.Id, attendingDoctorId: _doctor.Id);
        old.IsClosed = true;
        await AddAsync(old);
        await AddAsync(new BedAllocation { BedId = _bed.Id, PatientId = _patient.Id, EncounterId = old.Id, AdmittedByUserId = _nurse.Id, AdmittedAtUtc = Utc("2027-01-02 12:00") });
        var row = Assert.Single(await StayAsync("2027-01-04 09:00", Doctor, s => s.GetCurrentAsync(doctorUserId: _nurse.Id))); // shown to every doctor
        Assert.Null(row.AdmissionId);

        Assert.Equal(1, await CountSuccessesAsync(Enumerable.Repeat<Func<Task>>(
            () => StayAsync("2027-01-04 09:00", Doctor, s => s.RegisterAsync(row.AllocationId, new RegisterStayRequest(null, "Fracture"))), 3)));
        row = Assert.Single(await StayAsync("2027-01-04 09:00", Doctor, s => s.GetCurrentAsync(doctorUserId: _doctor.Id)));
        Assert.Equal((Utc("2027-01-02 12:00"), "Fracture"), (row.AdmittedAtUtc, row.Reason));
        Assert.NotEqual(old.Id, (await StayAsync("2027-01-04 09:00", Doctor, s => s.GetAsync(row.AdmissionId!.Value)))!.EncounterId);
        Assert.Equal("Outpatient", await ReadAsync(c => c.ClinicalEncounters.Where(e => e.Id == old.Id).Select(e => e.EncounterType).SingleAsync()));
    }

    private async Task<(Guid Stay, Prescription Prescription)> PrescribeAsync(string at, int? days = null)
    {
        var id = await AdmitAsync(at);
        var encounter = await ReadAsync(c => c.Admissions.Select(a => a.EncounterId).SingleAsync());
        var prescription = TestFixtures.CreatePrescription(encounterId: encounter, patientId: _patient.Id, prescribedByUserId: _doctor.Id, medicationId: _medication.Id);
        prescription.DurationDays = days;
        await AddAsync(prescription);
        return (id, prescription);
    }

    private Task TimesAsync(string at, Guid prescription, string times, string? previous = null, ICurrentUser? user = null) =>
        RoundAsync(at, user ?? Nurse, s => s.SetTimesAsync(prescription, new SetMedicationTimesRequest(times.Split(' ', StringSplitOptions.RemoveEmptyEntries), previous)));

    private Task DoseAsync(string at, Guid prescription, string? due, string status = DoseStatus.Given, string? remark = null, Guid? id = null, string? happened = null) =>
        RoundAsync(at, Nurse, s => s.RecordAsync(prescription, new RecordDoseRequest(id ?? Guid.NewGuid(), due is null ? null : Utc(due), status, happened is null ? null : Utc(happened), remark)));

    private async Task<string[]> DueAsync(string at, Guid stay) =>
        [.. (await RoundAsync(at, Nurse, s => s.GetChartAsync(stay))).Single().Due.Select(d => d.AddHours(2).ToString("d HH:mm"))];

    [PostgresFact]
    public async Task Doses_AreDueAtTheirTimes_AndRecordedOnce()
    {
        var (stay, prescription) = await PrescribeAsync("2027-01-04 10:00");
        await Assert.ThrowsAsync<ArgumentException>(() => TimesAsync("2027-01-04 10:00", prescription.Id, "25:00"));
        await TimesAsync("2027-01-04 10:00", prescription.Id, "20:00 8:00 14:00");
        Assert.Equal(["4 14:00", "4 20:00"], await DueAsync("2027-01-04 10:00", stay)); // not the one before the times were set
        Assert.Equal(["4 14:00", "4 20:00", "5 08:00"], await DueAsync("2027-01-04 20:30", stay));
        Assert.Equal(2, (await StayAsync("2027-01-04 20:30", Nurse, s => s.GetCurrentAsync())).Single().DosesOverdue);

        Assert.Equal(1, await CountSuccessesAsync(Enumerable.Repeat<Func<Task>>(() => DoseAsync("2027-01-04 14:05", prescription.Id, "2027-01-04 14:00"), 5)));
        await Assert.ThrowsAsync<ArgumentException>(() => DoseAsync("2027-01-04 20:05", prescription.Id, "2027-01-04 20:00", DoseStatus.Refused));
        await DoseAsync("2027-01-04 20:05", prescription.Id, "2027-01-04 20:00", DoseStatus.Refused, "Nausea");
        await Assert.ThrowsAsync<InvalidOperationException>(() => DoseAsync("2027-01-04 20:05", prescription.Id, "2027-01-04 19:00"));
        await Assert.ThrowsAsync<ArgumentException>(() => DoseAsync("2027-01-04 20:05", prescription.Id, null, happened: "2027-01-05 08:00"));
        var extra = Guid.NewGuid();
        Assert.Equal(1, await CountSuccessesAsync(Enumerable.Repeat<Func<Task>>(() => DoseAsync("2027-01-04 23:00", prescription.Id, null, id: extra), 3)));
        Assert.Equal(["5 08:00"], await DueAsync("2027-01-04 23:00", stay));

        // A wrong record stays visible, and the dose can be recorded again.
        var wrong = (await RoundAsync("2027-01-04 23:00", Nurse, s => s.GetChartAsync(stay))).Single().Doses.Single(d => d.Status == DoseStatus.Refused);
        await RoundAsync("2027-01-04 23:00", Nurse, s => s.VoidAsync(wrong.Id, new VoidDoseRequest("Wrong patient")));
        Assert.Equal(["4 20:00", "5 08:00"], await DueAsync("2027-01-04 23:00", stay));
        await DoseAsync("2027-01-04 23:05", prescription.Id, "2027-01-04 20:00", happened: "2027-01-04 20:10");
        Assert.Equal(4, (await RoundAsync("2027-01-04 23:05", Nurse, s => s.GetChartAsync(stay))).Single().Doses.Count);
    }

    [PostgresFact]
    public async Task ChangedAndStoppedTimes_KeepWhatWasDueBefore()
    {
        var (stay, prescription) = await PrescribeAsync("2027-01-04 07:00", days: 2);
        await TimesAsync("2027-01-04 07:00", prescription.Id, "08:00 20:00");
        await Assert.ThrowsAsync<InvalidOperationException>(() => TimesAsync("2027-01-04 12:00", prescription.Id, "09:00", previous: "10:00"));
        await TimesAsync("2027-01-04 12:00", prescription.Id, "09:00 21:00", previous: "08:00,20:00");
        // 8:00 was due under the old times; the two days still end on the 6th at 7:00.
        Assert.Equal(["4 08:00", "4 21:00", "5 09:00", "5 21:00"], await DueAsync("2027-01-06 12:00", stay));
        await Assert.ThrowsAsync<InvalidOperationException>(() => TimesAsync("2027-01-06 12:00", prescription.Id, "10:00"));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => TimesAsync("2027-01-05 12:00", prescription.Id, "", "09:00,21:00"));
        await TimesAsync("2027-01-05 12:00", prescription.Id, "", "09:00,21:00", Doctor);
        Assert.Equal(["4 08:00", "4 21:00", "5 09:00"], await DueAsync("2027-01-06 12:00", stay));
        Assert.Equal(3, (await RoundAsync("2027-01-05 12:00", Nurse, s => s.GetDueAsync(_general.Id))).Count);
        Assert.Empty(await RoundAsync("2027-01-05 12:00", Nurse, s => s.GetDueAsync(_icu.Id)));
    }

    [PostgresFact]
    public async Task NothingIsDue_AfterThePatientLeft_OrThePrescriptionWasCancelled()
    {
        var (stay, prescription) = await PrescribeAsync("2027-01-04 07:00");
        await TimesAsync("2027-01-04 07:00", prescription.Id, "08:00 20:00");
        await ReadAsync(c => new PrescriptionService(c, At("2027-01-04 09:00")).CancelAsync(prescription.Id));
        Assert.Equal(["4 08:00"], await DueAsync("2027-01-05 12:00", stay));
        await DoseAsync("2027-01-04 09:05", prescription.Id, "2027-01-04 08:00", DoseStatus.Withheld, "Cancelled by the doctor");
        await Assert.ThrowsAsync<InvalidOperationException>(() => TimesAsync("2027-01-04 10:00", prescription.Id, "12:00"));
        await SummaryAsync("2027-01-04 11:00", stay, approve: true);
        await StayAsync("2027-01-04 12:00", Nurse, s => s.RecordLeftAsync(stay));
        await Assert.ThrowsAsync<InvalidOperationException>(() => DoseAsync("2027-01-04 13:00", prescription.Id, null));
        Assert.Empty(await RoundAsync("2027-01-04 13:00", Nurse, s => s.GetDueAsync(null)));
    }
}
