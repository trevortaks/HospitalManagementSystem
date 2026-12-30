using System.Net;
using System.Text;
using HospitalMS.Common.Constants;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace HospitalMS.Tests.IntegrationTests;

/// <summary>From the file of a medical aid to a printed claim, through the pages.</summary>
public sealed class TariffWorkflowTests() : WebWorkflow("Africa/Harare")
{
    [PostgresFact]
    public async Task FromAFile_ToChargeItems_AndAClaimWithCodes()
    {
        var patient = await AddAsync(TestFixtures.CreatePatient(firstName: "Jane"));
        var admin = await AddStaffAsync("boss", UserRoles.Admin);
        await AddStaffAsync("accounts", UserRoles.AccountsManager);
        await AddStaffAsync("nurse", UserRoles.Nurse);
        var fund = await AddAsync(TestFixtures.CreateInsuranceProvider(name: "Fund"));
        await AddAsync(new HospitalProfile { Name = "Clinic", Currency = "USD", CreatedByUserId = admin.Id });

        // The Admin adds a tariff and uploads its file, twice: the second one replaces the first.
        var boss = await SignInAsync("boss");
        var page = await boss.SubmitAsync("/tariffs", "/tariffs", ("Name", "Fund October"), ("Currency", "ZWG"), ("EffectiveFrom", "2024-10-01"), ("ExchangeRate", "25"));
        Assert.Contains("Tariff added.", page);
        TariffSchedule schedule;
        await using (var context = CreateContext()) schedule = await context.TariffSchedules.SingleAsync();
        var tariff = $"/tariffs/{schedule.Id}";
        var csv = Encoding.UTF8.GetBytes("Code,Description,Standard,Executive\n90050,First consultation,500,600\n90051,- by report only,BR,BR");
        Assert.Contains("cannot be read", await boss.UploadAsync(tariff, $"{tariff}/import", "file", "x.xlsx", "application/octet-stream", csv, ("section", "Medical")));
        for (var i = 0; i < 2; i++)
        {
            page = await boss.UploadAsync(tariff, $"{tariff}/import", "file", "fund.csv", "text/csv", csv, ("section", "Medical"));
            Assert.Contains("2 codes read.", page);
            Assert.Contains("1 codes have no amount", page);
        }
        Guid code;
        await using (var context = CreateContext())
        {
            Assert.Equal(2, await context.TariffItems.CountAsync());
            code = (await context.TariffItems.SingleAsync(i => i.Code == "90050")).Id;
            Assert.Equal(600m, (await context.TariffItems.SingleAsync(i => i.Id == code)).PlanAmounts["Executive"]);
        }
        Assert.Contains("First consultation", await boss.OpenAsync($"{tariff}?text=consult&section=Medical"));

        // It becomes a charge item for half as much again, and the tariff of the insurer.
        Assert.Contains("1 charge item added.", await boss.SubmitAsync(tariff, $"{tariff}/charge-items", ("itemIds", code.ToString()), ("markupPercent", "50"), ("returnUrl", tariff)));
        Assert.Contains("90050 (Medical)", await boss.OpenAsync("/billing/charge-items"));
        Assert.Contains("Tariffs saved.", await boss.SubmitAsync("/insurance/providers", $"/insurance/providers/{fund.Id}/tariffs", ("tariffScheduleIds", schedule.Id.ToString())));
        Assert.Contains("pays by this tariff", await boss.SubmitAsync(tariff, $"{tariff}/delete"));

        ChargeItem item;
        await using (var context = CreateContext()) item = await context.ChargeItems.SingleAsync();
        var edit = $"/billing/charge-items/{item.Id}/edit";
        Assert.Contains("In the tariff: First consultation", await boss.OpenAsync(edit));
        Assert.Contains("Charge item saved.", await boss.SubmitAsync(edit, edit, ("Description", "Consultation"), ("UnitPrice", "32.50"), ("TariffSection", "Medical"), ("TariffCode", "90050")));
        Assert.Contains("code 90050 already", await boss.SubmitAsync("/billing/charge-items/create", "/billing/charge-items/create", ("Code", "90050"), ("Description", "Twice"), ("UnitPrice", "1")));

        // Accounts see before the claim what the patient's plan pays, and print the claim with its codes.
        var accounts = await SignInAsync("accounts");
        var coverage = $"/insurance/patient/{patient.Id}";
        Assert.Contains("has no plan", await accounts.SubmitAsync(coverage, "/insurance/patient/add", ("PatientId", patient.Id.ToString()), ("ProviderId", fund.Id.ToString()), ("PolicyNumber", "M-7"), ("Plan", "Gold")));
        await accounts.SubmitAsync(coverage, "/insurance/patient/add", ("PatientId", patient.Id.ToString()), ("ProviderId", fund.Id.ToString()), ("PolicyNumber", "M-7"));
        PatientInsurance policy;
        await using (var context = CreateContext()) policy = await context.PatientInsurances.SingleAsync();
        Assert.Contains("Plan saved.", await accounts.SubmitAsync(coverage, $"/insurance/patient/{policy.Id}/plan", ("patientId", patient.Id.ToString()), ("plan", "Executive")));

        await accounts.SubmitAsync("/billing/invoices/create", "/billing/invoices/create", ("PatientId", patient.Id.ToString()));
        Invoice draft;
        await using (var context = CreateContext()) draft = await context.Invoices.SingleAsync();
        var invoice = $"/billing/invoices/{draft.Id}";
        await accounts.SubmitAsync(invoice, $"{invoice}/line-items", ("chargeItemId", item.Id.ToString()), ("quantity", "1"));
        var preview = $"{invoice}/claims/preview?patientInsuranceId={policy.Id}";
        page = await accounts.OpenAsync(preview); // still a draft
        Assert.Contains("Nothing has been filed", page);
        Assert.Contains("24.00", page); // 600 at 25
        Assert.Contains("8.50", page); // above the tariff
        await accounts.SubmitAsync(invoice, $"{invoice}/issue");
        Assert.Contains("Claim filed.", await accounts.SubmitAsync(invoice, $"{invoice}/claims", ("patientInsuranceId", policy.Id.ToString()), ("claimNumber", "C-1")));
        InsuranceClaim claim;
        await using (var context = CreateContext()) claim = await context.InsuranceClaims.Include(c => c.Lines).SingleAsync();
        Assert.Equal((32.5m, 24m, "90050"), (claim.Lines.Single().Charged, claim.Lines.Single().Tariff, claim.Lines.Single().TariffCode));
        Assert.Contains("Medical aid claim", await ReadPdfAsync(accounts, $"{invoice}/claims/{claim.Id}/pdf"));
        Assert.Equal(HttpStatusCode.NotFound, await accounts.StatusAsync($"/billing/invoices/{Guid.NewGuid()}/claims/{claim.Id}/pdf"));
        page = await accounts.OpenAsync($"{invoice}/claims/{claim.Id}");
        Assert.Contains("Medical aid claim", page);
        Assert.Contains("90050", page);
        Assert.Equal(HttpStatusCode.NotFound, await accounts.StatusAsync($"/billing/invoices/{Guid.NewGuid()}/claims/{claim.Id}"));

        // Accounts look things up but change nothing; others see none of it.
        Assert.DoesNotContain("Upload a file", await accounts.OpenAsync(tariff));
        Assert.Equal(HttpStatusCode.Forbidden, await accounts.SubmitStatusAsync(coverage, $"{tariff}/delete"));
        Assert.Equal(HttpStatusCode.Forbidden, await accounts.StatusAsync(edit));
        Assert.Equal(HttpStatusCode.Forbidden, await (await SignInAsync("nurse")).StatusAsync(tariff));
    }
}
