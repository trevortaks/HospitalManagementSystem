using System.Net;
using HospitalMS.Common.Constants;
using HospitalMS.Data.Persistence.Entities;

namespace HospitalMS.Tests.IntegrationTests;

/// <summary>Pages that show the first of many records: what they leave out must be said, and found, and stay private.</summary>
public sealed class LongListWorkflowTests : WebWorkflow
{
    public override async Task InitializeAsync() { if (PostgresDatabase.Server is not null) await base.InitializeAsync(); }

    public override async Task DisposeAsync() { if (PostgresDatabase.Server is not null) await base.DisposeAsync(); }

    [PostgresFact]
    public async Task APatientsRecord_ShowsEachRole_OnlyItsParts()
    {
        var doctor = await AddStaffAsync("dr.banda", UserRoles.Doctor);
        foreach (var (name, role) in new[] { ("desk", UserRoles.Receptionist), ("nurse", UserRoles.Nurse), ("pharmacist", UserRoles.Pharmacist), ("lab", UserRoles.LabTechnician), ("money", UserRoles.AccountsManager) })
            await AddStaffAsync(name, role);
        var jane = await AddAsync(TestFixtures.CreatePatient(firstName: "Jane"));
        var other = await AddAsync(TestFixtures.CreatePatient(firstName: "Other"));
        for (var i = 0; i < 12; i++) await AddAsync(TestFixtures.CreateEncounter(patientId: i == 0 ? other.Id : jane.Id, attendingDoctorId: doctor.Id));
        await AddAsync(TestFixtures.CreateInvoice(patientId: jane.Id, createdByUserId: doctor.Id));
        string Part(string name) => $"/patients/{jane.Id}/records/{name}";

        var allowed = new Dictionary<string, string[]>
        {
            ["dr.banda"] = ["appointments", "encounters", "prescriptions", "lab-orders", "imaging", "invoices"],
            ["desk"] = ["appointments", "invoices"],
            ["nurse"] = ["appointments", "encounters", "lab-orders", "imaging"],
            ["pharmacist"] = ["prescriptions"],
            ["lab"] = ["lab-orders"],
            ["money"] = ["invoices"]
        };
        foreach (var (name, parts) in allowed)
        {
            var browser = await SignInAsync(name);
            foreach (var part in allowed["dr.banda"])
                Assert.True((parts.Contains(part) ? HttpStatusCode.OK : HttpStatusCode.NotFound) == await browser.StatusAsync(Part(part)), $"{part} for {name}");
            // The page itself offers no tab for the rest, and no number either.
            if (name is "pharmacist" or "lab" or "money")
            {
                Assert.Equal(HttpStatusCode.Forbidden, await browser.StatusAsync($"/patients/{jane.Id}"));
                continue;
            }
            var page = await browser.OpenAsync($"/patients/{jane.Id}");
            foreach (var part in allowed["dr.banda"].Skip(1)) Assert.True(parts.Contains(part) == page.Contains(Part(part)), $"tab {part} for {name}");
        }
        // Someone who is not signed in gets the sign-in page, not records.
        Assert.DoesNotContain("table", await Browser().OpenAsync(Part("encounters")));

        var banda = await SignInAsync("dr.banda");
        Assert.Equal(HttpStatusCode.NotFound, await banda.StatusAsync(Part("secrets")));
        var tab = await banda.OpenAsync(Part("encounters"));
        Assert.Contains("The latest 10 of 11", tab);
        Assert.Contains($"/encounters?patientId={jane.Id}", tab);
        var all = await banda.OpenAsync($"/encounters?patientId={jane.Id}");
        Assert.DoesNotContain("Other", all);
        Assert.Contains("Only Jane", await banda.OpenAsync($"/billing/invoices?patientId={jane.Id}"));
        Assert.Contains("12", await banda.OpenAsync($"/encounters?doctorId={doctor.Id}"));
        Assert.Contains("name=\"doctorId\" value=\"" + doctor.Id, await banda.OpenAsync($"/encounters?doctorId={doctor.Id}")); // a search stays with this doctor
    }

    [PostgresFact]
    public async Task Lists_SearchFilterAndPage_InTheDatabase()
    {
        var boss = await AddStaffAsync("boss", UserRoles.Admin);
        for (var i = 0; i < 30; i++) await AddStaffAsync($"nurse{i:00}", UserRoles.Nurse);
        var medicines = await AddAsync(new InventoryCategory { Name = "Medicines" });
        var linen = await AddAsync(new InventoryCategory { Name = "Linen" });
        for (var i = 0; i < 28; i++) await AddAsync(new InventoryItem { CategoryId = medicines.Id, Code = $"M{i:00}", Name = $"Pills {i:00}", CurrentStock = i == 3 ? 0 : 90, ReorderLevel = 5 });
        await AddAsync(new InventoryItem { CategoryId = linen.Id, Code = "L1", Name = "Sheets", CurrentStock = 90 });
        await AddAsync(new Supplier { Name = "Closed down", IsActive = false });

        var browser = await SignInAsync("boss");
        var page = await browser.OpenAsync("/nurses");
        Assert.Contains("nurse24", page);
        Assert.DoesNotContain("nurse25", page);
        Assert.Contains(">30<", page); // the number above the list counts everyone
        Assert.Contains("nurse25", await browser.OpenAsync("/nurses?page=2"));
        page = await browser.OpenAsync("/nurses?text=nurse17");
        Assert.Contains("nurse17", page);
        Assert.DoesNotContain("nurse18", page);
        Assert.Contains("No nurse matches", await browser.OpenAsync("/nurses?text=nobody"));

        page = await browser.OpenAsync($"/inventory/items?categoryId={medicines.Id}");
        Assert.DoesNotContain("Sheets", page);
        Assert.Contains($"categoryId={medicines.Id}&page=2", page); // the next page keeps the category
        page = await browser.OpenAsync("/inventory/items?lowStockOnly=true");
        Assert.Contains("Pills 03", page);
        Assert.DoesNotContain("Pills 04", page);

        // The numbers on the dashboard are the same for everyone who sees them; the accounts behind them are for an Admin.
        await AddStaffAsync("desk", UserRoles.Receptionist);
        var desk = await SignInAsync("desk");
        foreach (var someone in new[] { browser, desk })
            Assert.Matches("stat-value\">30</div>\\s*<div class=\"stat-label\">Nurses", await someone.OpenAsync("/dashboard"));
        Assert.Equal(HttpStatusCode.Forbidden, await desk.StatusAsync("/nurses"));

        // What is no longer used is not offered in forms.
        Assert.Equal("[]", await browser.OpenAsync("/pick-lists/suppliers"));
        Assert.Contains("Sheets", await browser.OpenAsync("/pick-lists/stock-items?q=shee"));
        Assert.Contains(boss.Username, await browser.OpenAsync("/hr")); // has no record yet, so can be added
        var nurse = await SignInAsync("nurse01");
        Assert.NotEqual(HttpStatusCode.OK, await nurse.StatusAsync("/pick-lists/employees"));
        Assert.NotEqual(HttpStatusCode.OK, await nurse.StatusAsync("/pick-lists/suppliers"));
    }
}
