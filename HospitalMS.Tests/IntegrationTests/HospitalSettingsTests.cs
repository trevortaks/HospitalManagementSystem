using System.Net;
using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using HospitalMS.Common.Constants;
using HospitalMS.Data.Persistence.Entities;
using HospitalMS.Tests.UnitTests;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;

namespace HospitalMS.Tests.IntegrationTests;

/// <summary>An Admin sets up the hospital's details and rules, and documents and pages follow.</summary>
public sealed class HospitalSettingsTests : WebWorkflow
{
    private readonly DirectoryInfo _files = Directory.CreateTempSubdirectory("hms-files-");

    protected override void ConfigureApi(IWebHostBuilder host) => host.UseSetting("FileStorage:BasePath", _files.FullName);

    public override async Task DisposeAsync()
    {
        await base.DisposeAsync();
        _files.Delete(recursive: true);
    }

    private static Task<string> SaveAsync(PageBrowser boss, long version, string name = "St Anne's Hospital", params (string, string)[] more) =>
        boss.SubmitAsync("/settings", "/settings/profile", [("Version", version.ToString()), ("Name", name), .. more]);

    private const string Saved = "The hospital's details are saved.";

    private async Task<(PageBrowser Boss, User Admin)> BossAsync()
    {
        var admin = await AddStaffAsync("boss", UserRoles.Admin);
        return (await SignInAsync("boss"), admin);
    }

    /// <summary>A draft with one line of 25.00.</summary>
    private async Task<Invoice> AddDraftAsync(Guid patientId, Guid userId, string number)
    {
        var item = await AddAsync(TestFixtures.CreateChargeItem(code: $"C-{number}", unitPrice: 25));
        return await AddAsync(new Invoice
        {
            InvoiceNumber = number, PatientId = patientId, CreatedByUserId = userId, SubtotalAmount = 25, TotalAmount = 25,
            LineItems = [new() { ChargeItemId = item.Id, Description = "Consultation", Quantity = 1, UnitPrice = 25, TotalPrice = 25 }]
        });
    }

    [PostgresFact]
    public async Task Documents_ShowTheHospital_AndIssuedOnesKeepWhatTheyWereIssuedWith()
    {
        var (boss, admin) = await BossAsync();
        var patient = await AddAsync(TestFixtures.CreatePatient());
        Invoice old = await AddDraftAsync(patient.Id, admin.Id, "INV-OLD"), draft = await AddDraftAsync(patient.Id, admin.Id, "INV-NEW");
        string Page(Invoice i) => $"/billing/invoices/{i.Id}";
        await boss.SubmitAsync(Page(old), $"{Page(old)}/issue"); // before anything is set up
        var page = await boss.OpenAsync(Page(old));
        Assert.Contains("Hospital Management System", page);
        Assert.DoesNotContain("USD", page);

        // Amounts exist, so someone has to say what they are in.
        Assert.Contains("Confirm that their amounts are in the chosen currency", await SaveAsync(boss, 0, more: ("Currency", "USD")));
        page = await boss.UploadAsync("/settings", "/settings/profile", "Logo", "logo.html", "text/html", TestImages.Png,
            ("Version", "0"), ("Name", "St Anne's Hospital"), ("TradingName", "St Anne's"), ("PhysicalAddress", "1 Main Road\nHarare"),
            ("Phone", "+263 24 270 0000"), ("Email", "info@stannes.example"), ("Website", "https://stannes.example"),
            ("RegistrationNumber", "R-77"), ("TaxNumber", "T-88"), ("DocumentFooter", "Thank you"), ("Currency", "USD"), ("ConfirmCurrency", "true"));
        Assert.Contains(Saved, page);

        page = await boss.OpenAsync(Page(draft)); // drafts show what counts now
        foreach (var text in new[] { "St Anne's Hospital", "Trading as St Anne's", "1 Main Road", "+263 24 270 0000 · info@stannes.example", "Reg. no. R-77 · Tax no. T-88", "Thank you", "USD\u00a025.00" })
            Assert.Contains(text, page);
        await boss.SubmitAsync(Page(draft), $"{Page(draft)}/issue");
        await boss.SubmitAsync(Page(draft), $"{Page(draft)}/payments", ("amount", "10"), ("method", "Cash"));
        Payment payment;
        long version;
        await using (var context = CreateContext())
        {
            payment = await context.Payments.SingleAsync();
            version = (await context.HospitalProfiles.SingleAsync()).Id;
            Assert.Equal(version, payment.ProfileId);
        }

        // The type comes from the content, whatever the browser said.
        using (var logo = await boss.GetAsync($"/hospital-logo/{version}"))
        {
            Assert.Equal("image/png", logo.Content.Headers.ContentType!.MediaType);
            Assert.Equal(TestImages.Png, await logo.Content.ReadAsByteArrayAsync());
        }

        // The hospital moves, renames itself and drops its logo. What was issued stays as it was, logo included.
        Assert.Contains(Saved, await SaveAsync(boss, version, "New Name Hospital", ("Currency", "USD"), ("RemoveLogo", "true"), ("DateFormat", "yyyy-MM-dd")));
        foreach (var url in new[] { Page(draft), $"{Page(draft)}/payments/{payment.Id}/receipt" })
        {
            page = await boss.OpenAsync(url);
            Assert.Contains("St Anne's Hospital", page);
            Assert.Contains($"/hospital-logo/{version}", page);
            Assert.DoesNotContain("New Name Hospital", page);
        }
        Assert.Equal(HttpStatusCode.OK, await boss.StatusAsync($"/hospital-logo/{version}"));
        Assert.Contains("Hospital Management System", await ReadPdfAsync(boss, $"{Page(old)}/pdf")); // as it was issued
        page = await boss.OpenAsync(Page(old));
        Assert.Contains("Hospital Management System", page);
        Assert.DoesNotContain("USD", page);
        Assert.Contains($"{DateTime.UtcNow:yyyy-MM-dd}", page);

        await using (var context = CreateContext())
        {
            var encounter = await AddAsync(TestFixtures.CreateEncounter(patientId: patient.Id, attendingDoctorId: admin.Id));
            var prescription = await AddAsync(TestFixtures.CreatePrescription(patientId: patient.Id, prescribedByUserId: admin.Id, encounterId: encounter.Id,
                medicationId: (await AddAsync(TestFixtures.CreateMedication())).Id));
            Assert.Contains("New Name Hospital", await boss.OpenAsync($"/prescriptions/{prescription.Id}/print"));
            Assert.Equal(2, await context.AuditEntries.CountAsync(a => a.EntityType == nameof(HospitalProfile) && a.PerformedByUserId == admin.Id));
        }
        foreach (var url in new[] { "/billing/invoices", "/reports", "/reports/revenue", "/billing/charge-items" })
            Assert.Contains("USD\u00a0", await boss.OpenAsync(url));
    }

    [PostgresFact]
    public async Task TheCurrency_CanBeCorrected_UntilSomethingWasMadeInIt()
    {
        var (boss, admin) = await BossAsync();
        Assert.Contains(Saved, await SaveAsync(boss, 0, more: ("Currency", "USD"))); // nothing recorded yet: no question
        Assert.Contains(Saved, await SaveAsync(boss, 1, more: ("Currency", "ZAR")));
        Assert.Contains("Choose a currency from the list.", await SaveAsync(boss, 2, more: ("Currency", "XXX")));

        var patient = await AddAsync(TestFixtures.CreatePatient());
        var draft = await AddDraftAsync(patient.Id, admin.Id, "INV-1");
        await boss.SubmitAsync($"/billing/invoices/{draft.Id}", $"/billing/invoices/{draft.Id}/issue");
        foreach (var other in new[] { "USD", "" })
            Assert.Contains("can no longer be changed", await SaveAsync(boss, 2, more: [("Currency", other), ("ConfirmCurrency", "true")]));
        Assert.Contains(Saved, await SaveAsync(boss, 2, "Another name", ("Currency", "ZAR"))); // the rest can change
    }

    [PostgresFact]
    public async Task APurchaseOrder_AlsoFixesTheCurrency()
    {
        var (boss, admin) = await BossAsync();
        await SaveAsync(boss, 0, more: ("Currency", "USD"));
        var supplier = await AddAsync(new Supplier { Name = "Pharma Ltd" });
        await AddAsync(new PurchaseOrder { SupplierId = supplier.Id, OrderedByUserId = admin.Id, OrderNumber = "PO-1" });
        Assert.Contains("can no longer be changed", await SaveAsync(boss, 1, more: [("Currency", "EUR"), ("ConfirmCurrency", "true")]));
        Assert.Contains("USD\u00a00.00", await boss.OpenAsync("/supply-chain/purchase-orders"));
    }

    [PostgresFact]
    public async Task WrongDetails_AreRefused_AndWhatWasTypedStays()
    {
        var (boss, _) = await BossAsync();
        foreach (var (field, value, message) in new[]
        {
            ("Phone", "call us", "Enter a telephone number"), ("Email", "nobody", "Enter an email address"),
            ("Website", "javascript:alert(1)", "Enter a website"), ("DateFormat", "'<b>'", "Choose a date format"),
            ("TradingName", new string('x', 151), "at most 150 characters"), ("TaxNumber", "1\n2", "must be on one line")
        })
        {
            var page = await SaveAsync(boss, 0, "Typed Name", (field, value));
            Assert.Contains(message, page);
            Assert.Contains("value=\"Typed Name\"", page);
        }
        Assert.Contains("Enter the hospital's name.", await SaveAsync(boss, 0, " "));
        Assert.Contains("must be a PNG or JPEG", await boss.UploadAsync("/settings", "/settings/profile", "Logo", "logo.png", "image/png",
            "<svg><script>alert(1)</script></svg>"u8.ToArray(), ("Version", "0"), ("Name", "A")));
        Assert.Empty(_files.GetFiles());

        Assert.Contains(Saved, await SaveAsync(boss, 0, "<b>First</b>"));
        Assert.Contains("Someone else changed the hospital's details", await SaveAsync(boss, 0, "Second")); // from a page opened earlier
        await using var context = CreateContext();
        Assert.Equal("<b>First</b>", (await context.HospitalProfiles.SingleAsync()).Name);
        using var raw = await boss.GetAsync("/settings");
        Assert.DoesNotContain("<b>First</b>", await raw.Content.ReadAsStringAsync());
    }

    [PostgresFact]
    public async Task OnlyAdmins_ChangeSettings_WhileEveryoneSignedInSeesTheLogo()
    {
        await BossAsync();
        await AddStaffAsync("accounts", UserRoles.AccountsManager);
        var accounts = await SignInAsync("accounts");
        Assert.Equal(HttpStatusCode.Forbidden, await accounts.StatusAsync("/settings"));
        foreach (var action in new[] { "/settings/profile", "/settings/appointments" })
            Assert.Equal(HttpStatusCode.Forbidden, await accounts.SubmitStatusAsync("/billing/invoices", action, ("Name", "Mine")));
        Assert.Equal(HttpStatusCode.NotFound, await accounts.StatusAsync("/hospital-logo/1"));
        await using var context = CreateContext();
        Assert.Empty(await context.HospitalProfiles.ToListAsync());
    }

    [PostgresFact]
    public async Task AppointmentRules_ApplyInTheForms_AndEachChangeIsAudited()
    {
        var (boss, admin) = await BossAsync();
        var before = AppointmentPolicy.Default;
        (string, string)[] Form(AppointmentPolicy rules, AppointmentPolicy previous) =>
        [
            .. from p in new[] { ("Rules", rules), ("Previous", previous) }
               from x in typeof(AppointmentPolicy).GetProperties().Where(x => x.PropertyType == typeof(int))
               select ($"{p.Item1}.{x.Name}", x.GetValue(p.Item2)!.ToString()!)
        ];
        var rules = new AppointmentPolicy(45, 30, 24, 12, 20);
        Assert.Contains("must be between 1 and 730 days", await boss.SubmitAsync("/settings", "/settings/appointments", Form(rules with { BookingHorizonDays = 0 }, before)));
        Assert.Contains("The appointment rules are saved.", await boss.SubmitAsync("/settings", "/settings/appointments", Form(rules, before)));
        Assert.Contains("Someone else changed", await boss.SubmitAsync("/settings", "/settings/appointments", Form(rules with { SlotMinutes = 60 }, before)));

        await using (var context = CreateContext())
        {
            var audits = await context.AuditEntries.Where(a => a.EntityType == nameof(HospitalSetting)).ToListAsync();
            Assert.Equal(5, audits.Count);
            Assert.All(audits, a => Assert.Equal(admin.Id, a.PerformedByUserId));
        }
        Assert.Contains("T09:45", await boss.OpenAsync("/appointments/create"));
        var (_, patient) = await AddPatientAccountAsync("jane", "Jane");
        var page = await patient.OpenAsync("/portal/appointments");
        Assert.Contains($"max=\"{DateTime.UtcNow.AddDays(30):yyyy-MM-dd}\"", page);
        Assert.Matches("<option value=\"45\" selected=\"selected\">", page);
    }

    [PostgresFact]
    public async Task PatientNumbers_FollowThePrefix_AndRegisteredPatientsKeepTheirs()
    {
        var (boss, admin) = await BossAsync();
        Task<string> RegisterAsync(string name) => boss.SubmitAsync("/patients/create", "/patients/create",
            ("FirstName", name), ("LastName", "Doe"), ("DateOfBirth", "1990-01-01"), ("Email", $"{name}@example.test"));
        Task<string> PrefixAsync(string prefix, string previous) =>
            boss.SubmitAsync("/settings", "/settings/patient-numbers", ("prefix", prefix), ("previous", previous));

        Assert.Contains("MRN-000001", await RegisterAsync("Jane"));
        Assert.Contains("must start with a letter", await PrefixAsync("1 2", "MRN-"));
        Assert.Contains("The prefix is saved.", await PrefixAsync(" sta/ ", "MRN-"));
        Assert.Contains("Someone else changed", await PrefixAsync("X-", "MRN-"));
        Assert.Contains("STA/000123", await boss.OpenAsync("/settings"));
        Assert.Contains("STA/000002", await RegisterAsync("John"));

        await using var context = CreateContext();
        Assert.Equal(["MRN-000001", "STA/000002"], await context.Patients.Select(p => p.MedicalRecordNumber).OrderBy(n => n).ToListAsync());
        Assert.Equal(admin.Id, (await context.HospitalSettings.SingleAsync()).UpdatedByUserId);
    }

    [PostgresFact]
    public async Task APayment_WaitsForAProfileThatIsBeingSaved()
    {
        var (_, admin) = await BossAsync();
        var patient = await AddAsync(TestFixtures.CreatePatient());
        var draft = await AddDraftAsync(patient.Id, admin.Id, "INV-1");
        await using var saving = CreateContext();
        await using var transaction = await saving.Database.BeginTransactionAsync();
        await saving.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({HospitalSettingsService.ProfileLock}, 0))");
        var profile = new HospitalProfile { Name = "New", Currency = "USD", CreatedAtUtc = DateTime.UtcNow, CreatedByUserId = admin.Id };
        saving.Add(profile);
        await saving.SaveChangesAsync();

        var issuing = Task.Run(async () =>
        {
            await using var context = CreateContext();
            return await new BillingService(context).IssueInvoiceAsync(draft.Id);
        });
        Assert.NotSame(issuing, await Task.WhenAny(issuing, Task.Delay(500)));
        await transaction.CommitAsync();
        await issuing;
        await using var check = CreateContext();
        Assert.Equal(profile.Id, (await check.Invoices.SingleAsync()).ProfileId);
    }
}
