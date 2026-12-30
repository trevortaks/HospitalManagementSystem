using System.Text;
using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using HospitalMS.Common.Time;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace HospitalMS.Tests.UnitTests;

public sealed class TariffServiceTests : IntegrationTestBase
{
    private static readonly DateOnly October = new(2024, 10, 1);
    private readonly Patient _patient = TestFixtures.CreatePatient();
    private readonly InsuranceProvider _provider = TestFixtures.CreateInsuranceProvider();
    private readonly User _user = TestFixtures.CreateUser();
    private TariffService _tariffs = null!;
    private InsuranceService _insurance = null!;
    private Guid _schedule;

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        Context.AddRange(_patient, _provider, _user, new HospitalProfile { Id = 1, Name = "Clinic", Currency = "USD" });
        await Context.SaveChangesAsync();
        (_tariffs, _insurance) = (new TariffService(Context), new InsuranceService(Context, new HospitalClock(TimeZoneInfo.FindSystemTimeZoneById("Africa/Harare"))));
        _schedule = (await _tariffs.CreateScheduleAsync(new("Fund 2024", "ZWG", October, 25m))).Id;
        await ImportAsync(TariffSection.Medical, """
            Code,Description,Standard,Executive
            90050,First consultation,500,600
            90051,Next consultation,250,300
            15000,Skin graft,BR,BR
            8161,Guard,100,100
            8161,Fluoride,50,50
            """);
        await _insurance.SetTariffsAsync(_provider.Id, [_schedule]);
    }

    private Task<TariffImportResult> ImportAsync(string section, string csv) =>
        _tariffs.ImportAsync(_schedule, new ImportTariffRequest(section, "list.csv", Encoding.UTF8.GetBytes(csv)));

    /// <summary>An issued invoice with one line for each charge item.</summary>
    private async Task<(Invoice Invoice, Guid Policy)> InvoiceAsync(string? plan, params (ChargeItem Item, int Quantity)[] lines)
    {
        var policy = await _insurance.AddPatientInsuranceAsync(new(_patient.Id, _provider.Id, "M-1", Plan: plan));
        var invoice = new Invoice { InvoiceNumber = "INV-1", PatientId = _patient.Id, CreatedByUserId = _user.Id, Status = InvoiceStatus.Issued, ProfileId = 1 };
        foreach (var (item, quantity) in lines)
        {
            Context.ChargeItems.Add(item);
            invoice.LineItems.Add(new InvoiceLineItem { ChargeItemId = item.Id, Description = item.Description, Quantity = quantity, UnitPrice = item.UnitPrice, TotalPrice = item.UnitPrice * quantity });
        }
        BillingService.RecalculateTotals(invoice);
        Context.Invoices.Add(invoice);
        await Context.SaveChangesAsync();
        return (invoice, policy.Id);
    }

    private static ChargeItem Charge(string code, decimal price, string? tariffCode, string? tariffName = null)
    {
        var item = TestFixtures.CreateChargeItem(code: code, description: code, unitPrice: price);
        (item.TariffSection, item.TariffCode, item.TariffName) = (tariffCode is null ? null : TariffSection.Medical, tariffCode, tariffName);
        return item;
    }

    [Fact]
    public async Task Claim_ShowsWhatTheInsurerPays_AndWhatIsLeft()
    {
        var (invoice, policy) = await InvoiceAsync("executive", (Charge("A", 30m, "90050"), 1), (Charge("B", 8m, "90051"), 2), (Charge("C", 40m, "15000"), 1), (Charge("D", 5m, null), 1), (Charge("E", 7m, "77777"), 1));

        var form = await _insurance.PreviewClaimAsync(invoice.Id, policy);

        Assert.Equal(("Fund 2024", "Executive"), (form.TariffName, form.Plan));
        // 600 and 300 ZWG at 25 to the dollar; the second is charged below the tariff, so only that much is expected.
        Assert.Equal((24m, 24m), (form.Lines.Single(l => l.Description == "A").Tariff, form.Lines.Single(l => l.Description == "B").Tariff));
        Assert.Equal((98m, 24m + 16m, 6m, 52m), (form.Charged, form.Expected, form.Shortfall, form.Unknown));
        Assert.Contains("BR", form.Lines.Single(l => l.Description == "C").Note);
        Assert.Contains("no tariff code", form.Lines.Single(l => l.Description == "D").Note);
        Assert.Contains("not in the tariff", form.Lines.Single(l => l.Description == "E").Note);
    }

    [Fact]
    public async Task FiledClaim_KeepsItsAmounts_WhenTheTariffChanges()
    {
        var (invoice, policy) = await InvoiceAsync(null, (Charge("A", 30m, "90050"), 1));
        var claim = await _insurance.CreateClaimAsync(new(invoice.Id, policy, "C-1"));

        await ImportAsync(TariffSection.Medical, "Code,Description,Fee\n90050,First consultation,1000");

        var line = Assert.Single((await _insurance.GetClaimFormAsync(claim.Id)).Lines);
        Assert.Equal(("90050", 20m), (line.TariffCode, line.Tariff));
        Assert.Equal(40m, Assert.Single((await _insurance.PreviewClaimAsync(invoice.Id, policy)).Lines).Tariff);
    }

    [Fact]
    public async Task DiscountsAndCreditNotes_AreNotClaimed()
    {
        var (invoice, policy) = await InvoiceAsync(null, (Charge("A", 60m, "90050"), 1), (Charge("B", 40m, "90051"), 1));
        (invoice.DiscountAmount, invoice.TotalAmount) = (10m, 90m);
        var second = invoice.LineItems.Single(l => l.Description == "B");
        Context.CreditNotes.Add(new CreditNote { Id = Guid.NewGuid(), Number = "CN-1", InvoiceId = invoice.Id, Cause = CreditCause.IncorrectCharge, Reason = "x", Amount = 36m,
            Status = CreditNoteStatus.Approved, RequestedByUserId = _user.Id, Lines = [new CreditNoteLine { InvoiceLineItemId = second.Id, Amount = 36m }] });
        await Context.SaveChangesAsync();

        var line = Assert.Single((await _insurance.PreviewClaimAsync(invoice.Id, policy)).Lines);
        Assert.Equal(("A", 54m), (line.Description, line.Charged));
    }

    [Fact]
    public async Task CodeListedTwice_UsesTheChosenLine_OrSaysThatItGuessed()
    {
        var (invoice, policy) = await InvoiceAsync(null, (Charge("A", 30m, "8161", "Guard"), 1), (Charge("B", 30m, "8161"), 1));

        var lines = (await _insurance.PreviewClaimAsync(invoice.Id, policy)).Lines;

        Assert.Equal((4m, null), (lines[0].Tariff, lines[0].Note));
        Assert.Equal(2m, lines[1].Tariff);
        Assert.Contains("more than once", lines[1].Note);
    }

    [Fact]
    public async Task WithoutARate_CodesAreShownButNoAmounts()
    {
        var schedule = (await _tariffs.GetScheduleAsync(_schedule))!;
        Assert.False(schedule.NeedsRate);
        Assert.True((await _tariffs.UpdateScheduleAsync(_schedule, new("Fund 2024", "ZWG", October, null, schedule.Version))).NeedsRate);
        var (invoice, policy) = await InvoiceAsync(null, (Charge("A", 30m, "90050"), 1));

        var line = Assert.Single((await _insurance.PreviewClaimAsync(invoice.Id, policy)).Lines);

        Assert.Equal(("90050", null), (line.TariffCode, line.Tariff));
        await Assert.ThrowsAsync<InvalidOperationException>(() => _tariffs.AddChargeItemsAsync(_schedule, new([Guid.NewGuid()])));
    }

    [Fact]
    public async Task Import_ReplacesItsOwnListOnly_AndReportsWhatToCheck()
    {
        await ImportAsync(TariffSection.Medicines, "Code,Description,Fee\n2006,Tablets,8");
        var result = await ImportAsync(TariffSection.Medical, "Code,Description,Fee\n90050,Consultation,1\n8161,Guard,1\n8161,Fluoride,2\n15000,Graft,FFS");

        Assert.Equal((4, 1), (result.Codes, result.WithoutAmount));
        Assert.Equal(["8161"], result.Repeated);
        var counts = (await _tariffs.GetScheduleAsync(_schedule))!.Counts;
        Assert.Equal((4, 1), (counts[TariffSection.Medical], counts[TariffSection.Medicines]));
        await Assert.ThrowsAsync<ArgumentException>(() => ImportAsync(TariffSection.Medical, "nothing"));
        Assert.Equal(4, (await _tariffs.GetScheduleAsync(_schedule))!.Counts[TariffSection.Medical]);
    }

    [Fact]
    public async Task ChargeItems_AreMadeFromCodes_WithAnAddition()
    {
        Context.ChargeItems.Add(TestFixtures.CreateChargeItem(code: "90051", unitPrice: 99m));
        await Context.SaveChangesAsync();
        var items = (await _tariffs.SearchItemsAsync(_schedule, null, new ListQuery())).Items;

        var result = await _tariffs.AddChargeItemsAsync(_schedule, new([.. items.Where(i => i.Code != "8161").Select(i => i.Id)], 50m));

        Assert.Equal((1, 2), (result.Added, result.Skipped.Count)); // one exists, one has no amount
        var made = await Context.ChargeItems.SingleAsync(c => c.Code == "90050");
        Assert.Equal((30m, TariffSection.Medical, "90050", "First consultation"), (made.UnitPrice, made.TariffSection, made.TariffCode, made.TariffName));
        Assert.Equal(99m, (await Context.ChargeItems.SingleAsync(c => c.Code == "90051")).UnitPrice);
    }

    /// <summary>Makes the invoice one of a visit that began at this time.</summary>
    private async Task TreatedAsync(Invoice invoice, DateTime startedAtUtc)
    {
        var encounter = await Context.ClinicalEncounters.FindAsync(invoice.EncounterId ?? Guid.Empty);
        if (encounter is null)
        {
            encounter = new ClinicalEncounter { PatientId = _patient.Id, AttendingDoctorId = _user.Id, EncounterType = EncounterType.Outpatient };
            Context.ClinicalEncounters.Add(encounter);
            invoice.EncounterId = encounter.Id;
        }
        encounter.StartedAtUtc = startedAtUtc;
        await Context.SaveChangesAsync();
    }

    private static DateTime Utc(int year, int month, int day, int hour = 9) => new(year, month, day, hour, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task Claim_GoesByTheTariffOfTheDayOfTreatment()
    {
        var newer = (await _tariffs.CreateScheduleAsync(new("Fund 2025", "USD", new(2025, 3, 1), null))).Id;
        await _tariffs.ImportAsync(newer, new(TariffSection.Medical, "list.csv", Encoding.UTF8.GetBytes("Code,Description,Basic,EXECUTIVE\n90050,First consultation,26,28")));
        await _insurance.SetTariffsAsync(_provider.Id, [newer, _schedule]);
        var (invoice, policy) = await InvoiceAsync("Executive", (Charge("A", 30m, "90050"), 1));

        async Task<(string?, decimal?)> OnAsync(DateTime startedAtUtc)
        {
            await TreatedAsync(invoice, startedAtUtc);
            var form = await _insurance.PreviewClaimAsync(invoice.Id, policy);
            return (form.TariffName, form.Lines.Single().Tariff);
        }

        Assert.Equal((null, null), await OnAsync(Utc(2024, 9, 30)));
        Assert.Equal(("Fund 2024", 24m), await OnAsync(Utc(2024, 9, 30, 23))); // 1 October in Harare
        Assert.Equal(("Fund 2024", 24m), await OnAsync(Utc(2025, 2, 28)));
        Assert.Equal(("Fund 2025", 28m), await OnAsync(Utc(2025, 3, 1)));

        await _insurance.SetPlanAsync(policy, "Standard"); // only the older tariff has it
        var line = (await _insurance.PreviewClaimAsync(invoice.Id, policy)).Lines.Single();
        Assert.Equal(26m, line.Tariff);
        Assert.Contains("no plan \"Standard\"", line.Note);
    }

    [Fact]
    public async Task ExpiredPolicy_CannotBeClaimedOn_ButOneThatExpiredAfterTheTreatmentCan()
    {
        var (invoice, policy) = await InvoiceAsync(null, (Charge("A", 30m, "90050"), 1));
        (await Context.PatientInsurances.FindAsync(policy))!.ExpiresAt = Utc(2025, 1, 31, 0);
        await TreatedAsync(invoice, Utc(2025, 2, 1));

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => _insurance.CreateClaimAsync(new(invoice.Id, policy, "C-1")));
        Assert.Contains("expired on 31 Jan 2025", error.Message);
        Assert.Empty(Context.InsuranceClaims);

        await TreatedAsync(invoice, Utc(2025, 1, 31)); // its last day; filed long after
        Assert.Equal("C-1", (await _insurance.CreateClaimAsync(new(invoice.Id, policy, "C-1"))).ClaimNumber);
    }

    [Fact]
    public async Task TwoTariffsOfAnInsurer_CannotStartOnTheSameDay()
    {
        var other = await _tariffs.CreateScheduleAsync(new("Other", "USD", October, null));
        await Assert.ThrowsAsync<ArgumentException>(() => _insurance.SetTariffsAsync(_provider.Id, [_schedule, other.Id]));

        other = await _tariffs.UpdateScheduleAsync(other.Id, new("Other", "USD", October.AddDays(1), null, other.Version));
        var both = await _insurance.SetTariffsAsync(_provider.Id, [_schedule, other.Id]);
        Assert.Equal(["Other", "Fund 2024"], both.Tariffs!.Select(t => t.Name));
        await Assert.ThrowsAsync<ArgumentException>(() => _tariffs.UpdateScheduleAsync(other.Id, new("Other", "USD", October, null, other.Version)));

        Assert.Empty((await _insurance.SetTariffsAsync(_provider.Id, [])).Tariffs!);
        await _tariffs.DeleteScheduleAsync(_schedule);
    }

    [Fact]
    public async Task Rules()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => _tariffs.DeleteScheduleAsync(_schedule)); // an insurer pays by it
        await Assert.ThrowsAsync<ArgumentException>(() => _tariffs.CreateScheduleAsync(new("fund 2024", "ZWG", October, null)));
        await Assert.ThrowsAsync<ArgumentException>(() => _tariffs.CreateScheduleAsync(new("Other", "ZiG", October, null)));
        await Assert.ThrowsAsync<ArgumentException>(() => _tariffs.CreateScheduleAsync(new("Other", "ZWG", October, 0m)));
        await Assert.ThrowsAsync<ArgumentException>(() => _insurance.AddPatientInsuranceAsync(new(_patient.Id, _provider.Id, "M-2", Plan: "Gold")));
        var billing = new BillingService(Context);
        await Assert.ThrowsAsync<ArgumentException>(() => billing.CreateChargeItemAsync(new("X", "X", null, 1m, TariffCode: "90050")));
        var item = await billing.CreateChargeItemAsync(new("X", "X", null, 1m, true, TariffSection.Medical, "90050"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => billing.CreateChargeItemAsync(new("X", "Again", null, 1m)));
        Assert.Null((await billing.UpdateChargeItemAsync(item.Id, new("X", null, 2m, TariffSection.Medical, " "))).TariffSection);
    }
}
