using HospitalMS.Common.Constants;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace HospitalMS.Tests.IntegrationTests;

/// <summary>Runs only when HOSPITALMS_TEST_BROWSER names a Chrome or Chromium program and there is a PostgreSQL server (see TESTING.md).</summary>
public sealed class BrowserFactAttribute : FactAttribute
{
    public const string Variable = "HOSPITALMS_TEST_BROWSER";
    public static readonly string? Program = Environment.GetEnvironmentVariable(Variable) is { Length: > 0 } value ? value : null;

    public BrowserFactAttribute()
    {
        if (Program is null || PostgresDatabase.Server is null) Skip = $"Set {Variable} and {PostgresDatabase.Variable} to run this test.";
    }
}

/// <summary>What only a browser can show: scripts, dialogs, the content security policy and the layout on a phone.</summary>
public sealed class BrowserTests() : WebWorkflow("Africa/Harare")
{
    private IPlaywright _playwright = null!;
    private IBrowser _browser = null!;
    private string _address = "";
    private readonly List<string> _problems = [];
    private readonly DirectoryInfo _files = Directory.CreateTempSubdirectory("hms-files-");

    protected override void ConfigureApi(IWebHostBuilder host)
    {
        host.UseSetting("FileStorage:BasePath", _files.FullName);
        host.UseSetting("Accounts:MfaKey", Convert.ToBase64String(new byte[32]));
    }

    public override async Task InitializeAsync()
    {
        if (BrowserFactAttribute.Program is null || PostgresDatabase.Server is null) return;
        await base.InitializeAsync();
        _playwright = await Playwright.CreateAsync();
        _browser = await _playwright.Chromium.LaunchAsync(new() { ExecutablePath = BrowserFactAttribute.Program, Args = ["--no-sandbox"] });
        _address = Listen();
    }

    public override async Task DisposeAsync()
    {
        if (_browser is not null)
        {
            await _browser.DisposeAsync();
            _playwright.Dispose();
            await base.DisposeAsync();
        }
        _files.Delete(recursive: true);
    }

    /// <summary>Signs in through the page. Script errors, refused scripts and failed requests are collected.</summary>
    private async Task<IPage> SignInPageAsync(string username, bool phone = false)
    {
        var context = await _browser.NewContextAsync(new()
        {
            BaseURL = _address, Locale = "en-GB", TimezoneId = "Africa/Harare",
            ViewportSize = phone ? new() { Width = 390, Height = 844 } : new() { Width = 1440, Height = 1000 }
        });
        context.SetDefaultTimeout(15_000);
        var page = await context.NewPageAsync();
        page.Console += (_, m) => { if (m.Type == "error") Report($"console: {m.Text}"); };
        page.PageError += (_, error) => Report($"script: {error}");
        page.Response += (_, r) => { if (r.Status >= 400) Report($"{r.Status} {r.Url}"); };
        page.Dialog += (_, dialog) => _ = dialog.AcceptAsync();
        await page.GotoAsync("/auth/login");
        await page.FillAsync("[name=Username]", username);
        await page.FillAsync("[name=Password]", Password);
        await page.ClickAsync("button[type=submit]");
        await Expect(page.Locator("#dashBody")).ToBeVisibleAsync();
        // The scripts stand at the end of the page, so it can be seen before they have run.
        await LoadedAsync(page);
        // Without these files the pages open just as well, and the checks below would mean nothing.
        Assert.True(await page.EvaluateAsync<bool>("[...document.styleSheets].every(s => s.cssRules.length > 0) && !!window.bootstrap"),
            "The test server does not serve the styles and scripts.");
        return page;

        void Report(string problem) { lock (_problems) _problems.Add($"{username} on {page.Url}: {problem}"); }
    }

    /// <summary>
    /// Asks the page itself, once. The event of WaitForLoadStateAsync can pass just before it starts to listen, and
    /// WaitForFunctionAsync asks again in a way that the content security policy refuses.
    /// </summary>
    private static Task LoadedAsync(IPage page) => page.EvaluateAsync("""
        document.readyState === 'complete' || new Promise((done, late) => {
            addEventListener('load', () => done(true));
            setTimeout(() => late(new Error('The page did not finish loading.')), 15000);
        })
        """);

    /// <summary>The content area scrolls by itself, so the document never gets wider than the window. Measured with all styles.</summary>
    private static async Task<bool> IsTooWideAsync(IPage page)
    {
        await LoadedAsync(page);
        return await page.EvaluateAsync<bool>("[document.documentElement, ...document.querySelectorAll('main.dash-content')].some(e => e.scrollWidth > e.clientWidth)");
    }

    private static void AssertNone(IEnumerable<string> problems)
    {
        var all = string.Join("\n", problems);
        Assert.True(all.Length == 0, all);
    }

    [BrowserFact]
    public async Task EveryPageInTheMenu_Opens_WithoutErrors_AndFitsAPhone()
    {
        var roles = new[]
        {
            UserRoles.Admin, UserRoles.Doctor, UserRoles.Nurse, UserRoles.Receptionist, UserRoles.LabTechnician,
            UserRoles.Pharmacist, UserRoles.AccountsManager, UserRoles.Radiologist, UserRoles.HRManager
        };
        foreach (var role in roles) await AddStaffAsync($"the-{role}", role);
        var patient = await AddAsync(TestFixtures.CreatePatient(firstName: "Jane"));
        await AddStaffAsync("the-patient", UserRoles.Patient, patient.Id);

        // A few at a time: each is a browser window of its own.
        var tooWide = new List<string>();
        await Parallel.ForEachAsync(roles.Select(r => $"the-{r}").Append("the-patient"), new ParallelOptions { MaxDegreeOfParallelism = 3 }, async (username, _) =>
        {
            var page = await SignInPageAsync(username, phone: true);
            var links = await page.Locator("a.sidebar-link, a.sidebar-footer").EvaluateAllAsync<string[]>("links => links.map(l => l.getAttribute('href')).filter(h => h && h.startsWith('/'))");
            Assert.NotEmpty(links);
            foreach (var link in links.Distinct())
            {
                await page.GotoAsync(link);
                if (await IsTooWideAsync(page)) lock (tooWide) tooWide.Add($"{username} {link} scrolls sideways on a phone");
            }
            await page.Context.CloseAsync();
        });
        AssertNone(_problems.Concat(tooWide));
    }

    [BrowserFact]
    public async Task ANewPassword_AndAnAuthenticatorApp_FromLinkToCode()
    {
        await AddStaffAsync("boss", UserRoles.Admin);
        var user = await AddStaffAsync("sister", UserRoles.Nurse);
        var boss = await SignInPageAsync("boss", phone: true);
        await boss.GotoAsync($"/users/{user.Id}");
        Assert.False(await IsTooWideAsync(boss));
        await boss.GetByRole(AriaRole.Button, new() { Name = "Create a link to hand over" }).ClickAsync();
        var link = await boss.Locator("#resetLink").InnerTextAsync();
        Assert.False(await IsTooWideAsync(boss));

        // The secret moves from the address into the form, and out of the address bar.
        var context = await _browser.NewContextAsync(new() { ViewportSize = new() { Width = 390, Height = 844 } });
        var visitor = await context.NewPageAsync();
        await visitor.GotoAsync(link);
        await Expect(visitor.Locator("#Token")).ToBeHiddenAsync();
        Assert.DoesNotContain("#", visitor.Url);
        const string password = "chosen-in-the-browser";
        await visitor.FillAsync("#Password", password);
        await visitor.FillAsync("#repeat", password);
        await visitor.GetByRole(AriaRole.Button, new() { Name = "Save the password" }).ClickAsync();
        await Expect(visitor.GetByText("Your new password is saved")).ToBeVisibleAsync();

        async Task EnterPasswordAsync()
        {
            await visitor.FillAsync("[name=Username]", "sister");
            await visitor.FillAsync("[name=Password]", password);
            await visitor.ClickAsync("button[type=submit]");
        }
        visitor.Dialog += (_, dialog) => _ = dialog.AcceptAsync();
        visitor.Console += (_, m) => { if (m.Type == "error") lock (_problems) _problems.Add($"visitor on {visitor.Url}: {m.Text}"); };
        await EnterPasswordAsync();
        await Expect(visitor.Locator("#dashBody")).ToBeVisibleAsync();
        await visitor.GotoAsync(_address + "account");
        await visitor.FillAsync("#startPassword", password);
        await visitor.GetByRole(AriaRole.Button, new() { Name = "Set up" }).ClickAsync();
        await Expect(visitor.Locator(".qr-code svg")).ToBeVisibleAsync();
        Assert.False(await IsTooWideAsync(visitor));
        var key = (await visitor.Locator(".secret-text").InnerTextAsync()).Replace(" ", "");
        string Code(int ahead) => new OtpNet.Totp(OtpNet.Base32Encoding.ToBytes(key)).ComputeTotp(DateTime.UtcNow.AddSeconds(30 * ahead));
        await visitor.FillAsync("#code", Code(0));
        await visitor.GetByRole(AriaRole.Button, new() { Name = "Switch on" }).ClickAsync();
        await Expect(visitor.Locator(".recovery-codes li")).ToHaveCountAsync(10);
        Assert.False(await IsTooWideAsync(visitor));

        await visitor.Context.ClearCookiesAsync();
        await visitor.GotoAsync(_address + "auth/login");
        await EnterPasswordAsync();
        await visitor.FillAsync("#code", Code(1));
        await visitor.ClickAsync("button[type=submit]");
        await Expect(visitor.Locator("#dashBody")).ToBeVisibleAsync();
        AssertNone(_problems);
    }

    [BrowserFact]
    public async Task ARefund_ACreditNote_AndAShift_FitAPhone()
    {
        await AddStaffAsync("boss", UserRoles.Admin);
        var ann = await AddStaffAsync("ann", UserRoles.AccountsManager);
        var patient = await AddAsync(TestFixtures.CreatePatient());
        var item = await AddAsync(TestFixtures.CreateChargeItem());
        var invoice = TestFixtures.CreateInvoice(patientId: patient.Id, createdByUserId: ann.Id, status: InvoiceStatus.Issued, totalAmount: 1250.5m);
        invoice.SubtotalAmount = invoice.TotalAmount;
        await AddAsync(invoice);
        await AddAsync(new InvoiceLineItem { InvoiceId = invoice.Id, ChargeItemId = item.Id, Description = "Consultation with a specialist", UnitPrice = 1250.5m, TotalPrice = 1250.5m });
        var url = $"/billing/invoices/{invoice.Id}";

        var page = await SignInPageAsync("ann", phone: true);
        async Task FitsAsync() => Assert.False(await IsTooWideAsync(page), page.Url);
        await page.GotoAsync("/finance/cashier");
        await page.FillAsync("#openingCash", "100");
        await page.GetByRole(AriaRole.Button, new() { Name = "Open shift" }).ClickAsync();
        await Expect(page.GetByText("Close the shift")).ToBeVisibleAsync();
        await page.GotoAsync(url);
        await page.FillAsync("[name=amount]", "1000");
        await page.GetByRole(AriaRole.Button, new() { Name = "Record", Exact = true }).ClickAsync();
        await FitsAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Refund", Exact = true }).ClickAsync();
        await FitsAsync();
        await page.FillAsync("#amount", "250.25");
        await page.FillAsync("#reason", "The scan was not done");
        await page.GetByRole(AriaRole.Button, new() { Name = "Ask for approval" }).ClickAsync();
        await Expect(page.GetByText("Waiting for approval")).ToBeVisibleAsync();
        await FitsAsync();
        var refund = page.Url;
        await page.GotoAsync($"/finance/credit-notes/new?invoiceId={invoice.Id}");
        await FitsAsync();
        await page.SelectOptionAsync("#cause", "IncorrectCharge");
        await page.FillAsync("#reason", "Charged as a specialist by mistake");
        await page.FillAsync("[name=amounts]", "300");
        await page.GetByRole(AriaRole.Button, new() { Name = "Ask for approval" }).ClickAsync();
        await Expect(page.GetByText("Not approved yet.")).ToBeVisibleAsync();
        await FitsAsync();
        var credit = page.Url;

        var boss = await SignInPageAsync("boss");
        boss.Dialog += (_, dialog) => _ = dialog.AcceptAsync();
        foreach (var request in new[] { refund, credit })
        {
            await boss.GotoAsync(request);
            await boss.GetByRole(AriaRole.Button, new() { Name = "Approve" }).ClickAsync();
            await Expect(boss.GetByRole(AriaRole.Link, new() { Name = "Open PDF" })).ToBeVisibleAsync();
        }

        await page.GotoAsync("/finance/cashier");
        await FitsAsync();
        foreach (var report in new[] { "collections", "revenue", "balances", "corrections", "shifts" })
        {
            await page.GotoAsync($"/finance/reports?name={report}");
            await FitsAsync();
        }
        await page.GotoAsync(url);
        await FitsAsync();
        AssertNone(_problems);
    }

    [BrowserFact]
    public async Task AStay_WithSearchBox_Dialogs_AndConfirmation()
    {
        await AddAsync(TestFixtures.CreatePatient(firstName: "Jane"));
        var doctor = await AddStaffAsync("dr.banda", UserRoles.Doctor);
        await AddStaffAsync("sister", UserRoles.Nurse);
        var ward = await AddAsync(TestFixtures.CreateWard(name: "Ward 1", wardType: WardType.General));
        await AddAsync(TestFixtures.CreateBed(wardId: ward.Id, bedNumber: "A1"));
        var medication = await AddAsync(TestFixtures.CreateMedication());

        var nurse = await SignInPageAsync("sister");
        await nurse.GotoAsync("/inpatients/admit");
        await nurse.Locator("#PatientSearch").PressSequentiallyAsync("Jane");
        await nurse.Locator("[role=listbox] [role=option]", new() { HasText = "Jane" }).First.ClickAsync();
        await nurse.SelectOptionAsync("#bedId", new SelectOptionValue { Index = 1 });
        await nurse.SelectOptionAsync("#doctorUserId", doctor.Id.ToString());
        await nurse.FillAsync("#reason", "Pneumonia");
        await nurse.GetByRole(AriaRole.Button, new() { Name = "Admit patient" }).ClickAsync();
        await Expect(nurse.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToContainTextAsync("Jane");
        Admission stay;
        await using (var context = CreateContext()) stay = await context.Admissions.SingleAsync();
        await AddAsync(TestFixtures.CreatePrescription(encounterId: stay.EncounterId, patientId: stay.PatientId, prescribedByUserId: doctor.Id, medicationId: medication.Id));

        // A note sent with a double click is saved once.
        await nurse.FillAsync("#text", "Slept well");
        await nurse.GetByRole(AriaRole.Button, new() { Name = "Save note" }).DblClickAsync();
        await Expect(nurse.Locator("article")).ToHaveCountAsync(1);

        // Refusing a dose needs a remark; the dialog says so before anything is sent.
        await nurse.GetByText("Set times").ClickAsync();
        await nurse.FillAsync("[name=times]", "00:00, 06:00, 12:00, 18:00");
        await nurse.GetByRole(AriaRole.Button, new() { Name = "Save times" }).ClickAsync();
        await nurse.Locator("button[data-due]").First.ClickAsync();
        await nurse.SelectOptionAsync("#doseStatus", "Refused");
        await Expect(nurse.Locator("#doseRemark")).ToHaveAttributeAsync("required", "");
        await nurse.FillAsync("#doseRemark", "Nausea");
        await nurse.GetByRole(AriaRole.Button, new() { Name = "Record", Exact = true }).ClickAsync();
        await Expect(nurse.GetByText("Recorded doses (1)")).ToBeVisibleAsync();

        var banda = await SignInPageAsync("dr.banda");
        await banda.GotoAsync($"/inpatients/{stay.Id}/discharge");
        await banda.SelectOptionAsync("#DischargeType", "Home");
        await banda.FillAsync("#FinalDiagnosis", "Pneumonia");
        await banda.FillAsync("#HospitalCourse", "Antibiotics");
        await banda.GetByRole(AriaRole.Button, new() { Name = "Approve discharge" }).ClickAsync();
        await Expect(banda.GetByText("approved the discharge")).ToBeVisibleAsync();

        await nurse.ReloadAsync();
        await nurse.GetByRole(AriaRole.Button, new() { Name = "Patient has left" }).ClickAsync();
        await Expect(nurse.GetByText("recorded by")).ToBeVisibleAsync();
        await using (var context = CreateContext()) Assert.Equal(AdmissionStatus.Discharged, (await context.Admissions.SingleAsync()).Status);

        var tooWide = new List<string>();
        await nurse.SetViewportSizeAsync(390, 844);
        foreach (var url in new[] { $"/inpatients/{stay.Id}", $"/inpatients/{stay.Id}/summary", "/inpatients/admit", "/inpatients/past", $"/encounters/{stay.EncounterId}", $"/beds/wards/{ward.Id}" })
        {
            await nurse.GotoAsync(url);
            if (await IsTooWideAsync(nurse)) tooWide.Add($"{url} scrolls sideways on a phone");
        }
        AssertNone(_problems.Concat(tooWide));
    }

    [BrowserFact]
    public async Task TheHospitalsDetails_AndLogo_AreOnThePrintedInvoice()
    {
        var admin = await AddStaffAsync("boss", UserRoles.Admin);
        var jane = await AddAsync(TestFixtures.CreatePatient(firstName: "Jane"));
        var item = await AddAsync(TestFixtures.CreateChargeItem(unitPrice: 1250));
        var invoice = await AddAsync(new Invoice
        {
            InvoiceNumber = "INV-1", PatientId = jane.Id, CreatedByUserId = admin.Id, SubtotalAmount = 1250, TotalAmount = 1250,
            LineItems = [new() { ChargeItemId = item.Id, Description = "Operation", Quantity = 1, UnitPrice = 1250, TotalPrice = 1250 }]
        });

        var boss = await SignInPageAsync("boss");
        var logo = await boss.Locator(".brand-name").First.ScreenshotAsync(); // a real picture, straight from the browser
        await boss.GotoAsync("/settings");
        await boss.FillAsync("#Name", "St Anne's Hospital");
        await boss.FillAsync("#PhysicalAddress", "1 Main Road\nHarare");
        await boss.FillAsync("#Phone", "+263 24 270 0000");
        await boss.FillAsync("#DocumentFooter", "Payment is due within 30 days.");
        await boss.SetInputFilesAsync("#Logo", new FilePayload { Name = "logo.png", MimeType = "image/png", Buffer = logo });
        await boss.SelectOptionAsync("#Currency", "USD");
        await boss.CheckAsync("[name=ConfirmCurrency]");
        await boss.GetByRole(AriaRole.Button, new() { Name = "Save hospital details" }).ClickAsync();
        await Expect(boss.GetByText("The hospital's details are saved.")).ToBeVisibleAsync();

        await boss.GotoAsync($"/billing/invoices/{invoice.Id}");
        await boss.GetByRole(AriaRole.Button, new() { Name = "Issue" }).ClickAsync();
        await Expect(boss.GetByText("Invoice issued.")).ToBeVisibleAsync();
        await boss.FillAsync("[name=amount]", "250");
        await boss.GetByRole(AriaRole.Button, new() { Name = "Record", Exact = true }).ClickAsync();
        await Expect(boss.GetByText("Payment recorded.")).ToBeVisibleAsync();
        await boss.EmulateMediaAsync(new() { Media = Media.Print });
        foreach (var text in new[] { "St Anne's Hospital", "1 Main Road", "Payment is due within 30 days." })
            await Expect(boss.GetByText(text)).ToBeVisibleAsync();
        await Expect(boss.GetByText("USD\u00a01,000.00")).ToBeVisibleAsync();
        Assert.True(await boss.EvaluateAsync<bool>("document.querySelector('.document-logo').naturalWidth > 0"), "The logo is not shown.");
        await boss.EmulateMediaAsync(new() { Media = Media.Screen });
        await Expect(boss.GetByText("Payment is due within 30 days.")).ToBeHiddenAsync();

        var tooWide = new List<string>();
        await boss.GetByRole(AriaRole.Link, new() { Name = "Receipt" }).ClickAsync();
        await Expect(boss.GetByText("Payment is due within 30 days.")).ToBeVisibleAsync();
        await boss.SetViewportSizeAsync(390, 844);
        foreach (var url in new[] { boss.Url, "/settings" })
        {
            await boss.GotoAsync(url);
            if (await IsTooWideAsync(boss)) tooWide.Add($"{url} scrolls sideways on a phone");
        }
        AssertNone(_problems.Concat(tooWide));
    }

    [BrowserFact]
    public async Task ThePatientsTabs_LoadWhenOpened_AndFormsFindRecordsBySearching()
    {
        var doctor = await AddStaffAsync("dr.banda", UserRoles.Doctor);
        await AddStaffAsync("boss", UserRoles.Admin);
        var medication = await AddAsync(TestFixtures.CreateMedication());
        var jane = await AddAsync(TestFixtures.CreatePatient(firstName: "Jane"));
        for (var i = 0; i < 12; i++)
        {
            var encounter = await AddAsync(TestFixtures.CreateEncounter(patientId: jane.Id, attendingDoctorId: doctor.Id));
            await AddAsync(TestFixtures.CreatePrescription(encounterId: encounter.Id, patientId: jane.Id, prescribedByUserId: doctor.Id, medicationId: medication.Id));
        }
        var supplier = await AddAsync(TestFixtures.CreateSupplier());
        var category = await AddAsync(TestFixtures.CreateInventoryCategory());
        foreach (var name in new[] { "Gloves", "Syringes" }) await AddAsync(new InventoryItem { CategoryId = category.Id, Code = name[..2], Name = name, UnitCost = 3 });

        var banda = await SignInPageAsync("dr.banda", phone: true);
        var asked = new List<string>();
        banda.Request += (_, r) => { if (r.Url.Contains("/records/")) asked.Add(r.Url[(r.Url.LastIndexOf('/') + 1)..]); };
        await banda.GotoAsync($"/patients/{jane.Id}");
        Assert.Empty(asked);
        await Expect(banda.Locator("#tab-enc")).ToContainTextAsync("12"); // the number is there before the records
        await banda.ClickAsync("#tab-enc");
        await Expect(banda.Locator("#pane-enc tbody tr")).ToHaveCountAsync(10);
        await banda.ClickAsync("#tab-rx");
        await Expect(banda.Locator("#pane-rx tbody tr")).ToHaveCountAsync(10);
        await banda.ClickAsync("#tab-enc");
        await Expect(banda.Locator("#pane-enc")).ToBeVisibleAsync();
        Assert.Equal(["encounters", "prescriptions"], asked); // once each
        Assert.False(await IsTooWideAsync(banda));

        // Without a connection it says so, and opening the tab again tries again.
        await banda.Context.SetOfflineAsync(true);
        await banda.ClickAsync("#tab-lab");
        await Expect(banda.Locator("#pane-lab")).ToContainTextAsync("could not be loaded");
        await banda.Context.SetOfflineAsync(false);
        await banda.ClickAsync("#tab-enc");
        await banda.ClickAsync("#tab-lab");
        await Expect(banda.Locator("#pane-lab")).ToContainTextAsync("No lab orders recorded.");
        _problems.RemoveAll(p => p.Contains("ERR_INTERNET_DISCONNECTED"));

        await banda.ClickAsync("#tab-enc");
        await banda.Locator("#pane-enc").GetByRole(AriaRole.Link, new() { Name = "See all" }).ClickAsync();
        await Expect(banda.Locator("tbody tr")).ToHaveCountAsync(12);

        // An order with two lines: each has a search box of its own, and brings its usual cost.
        var boss = await SignInPageAsync("boss");
        await boss.GotoAsync("/supply-chain/purchase-orders/create");
        await boss.ClickAsync("#addLineBtn");
        await boss.Locator("#SupplierSearch").PressSequentiallyAsync("med");
        await boss.Locator("#SupplierSearchList [role=option]", new() { HasText = "med" }).First.ClickAsync();
        await boss.Locator("#ItemSearch1").PressSequentiallyAsync("glo");
        await boss.Locator("#ItemSearchList1 [role=option]", new() { HasText = "glo" }).First.ClickAsync();
        await Expect(boss.Locator("[name=UnitCosts]").First).ToHaveValueAsync("3");
        await boss.Locator("#ItemSearch2").PressSequentiallyAsync("syr");
        await boss.Locator("main button[type=submit]").ClickAsync(); // nothing chosen yet on the second line
        await Expect(boss.GetByText("Choose an item from the list.")).ToBeVisibleAsync();
        await boss.Locator("#ItemSearch2").ClickAsync();
        await boss.Locator("#ItemSearchList2 [role=option]", new() { HasText = "syr" }).ClickAsync();
        await boss.Locator("main button[type=submit]").ClickAsync();
        await Expect(boss.GetByText("Gloves").First).ToBeVisibleAsync();
        await using (var context = CreateContext())
        {
            var order = await context.PurchaseOrders.Include(o => o.Lines).SingleAsync();
            Assert.Equal((supplier.Id, 2), (order.SupplierId, order.Lines.Select(l => l.InventoryItemId).Distinct().Count()));
        }

        // Prescribing: a controlled medication says so, and the order goes to the medication that was chosen.
        await AddAsync(TestFixtures.CreateMedication(genericName: "Morphine", brandName: null, isControlled: true));
        await banda.GotoAsync($"/prescriptions/create?patientId={jane.Id}");
        await banda.Locator("#MedicationSearch").PressSequentiallyAsync("amox");
        await banda.Locator("#MedicationSearchList [role=option]", new() { HasText = "amox" }).First.ClickAsync();
        await Expect(banda.Locator("#controlledAlert")).ToBeHiddenAsync();
        await banda.Locator("#MedicationSearch").FillAsync("");
        await banda.Locator("#MedicationSearch").PressSequentiallyAsync("morph");
        await banda.Locator("#MedicationSearchList [role=option]", new() { HasText = "morph" }).First.ClickAsync();
        await Expect(banda.Locator("#controlledAlert")).ToBeVisibleAsync();
        Assert.False(await IsTooWideAsync(banda));

        // The same during a consultation. Unsaved notes do not carry an order without a medication past the check.
        var visit = await AddAsync(TestFixtures.CreateAppointment(patientId: jane.Id, doctorUserId: doctor.Id));
        var consultation = TestFixtures.CreateEncounter(patientId: jane.Id, attendingDoctorId: doctor.Id);
        consultation.AppointmentId = visit.Id;
        await AddAsync(consultation);
        await banda.GotoAsync($"/appointments/{visit.Id}/orders");
        await banda.Locator("#notesForm textarea").First.FillAsync("Coughs at night");
        await banda.FillAsync("#dose", "5 mg");
        await banda.FillAsync("#frequency", "OD");
        await banda.GetByRole(AriaRole.Button, new() { Name = "Prescribe", Exact = true }).ClickAsync();
        await Expect(banda.GetByText("Choose a medication from the list.")).ToBeVisibleAsync();
        await banda.Locator("#medicationSearch").PressSequentiallyAsync("morph");
        await banda.Locator("#medicationSearchList [role=option]", new() { HasText = "morph" }).First.ClickAsync();
        await banda.GetByRole(AriaRole.Button, new() { Name = "Prescribe", Exact = true }).ClickAsync();
        await Expect(banda.Locator("table").GetByText("Morphine")).ToBeVisibleAsync();
        await using (var context = CreateContext())
            Assert.Equal(1, await context.Prescriptions.CountAsync(p => p.EncounterId == consultation.Id && p.Medication.GenericName == "Morphine"));

        // An optional box: words that name nothing are not left out silently.
        await boss.GotoAsync($"/medications/{medication.Id}/stock");
        await boss.Locator("#InventoryItemSearch").PressSequentiallyAsync("nothing like it");
        await boss.Locator("main button[type=submit]").ClickAsync();
        await Expect(boss.GetByText("Choose one from the list, or empty the box.")).ToBeVisibleAsync();
        await boss.Locator("#InventoryItemSearch").FillAsync("");
        await boss.Locator("#InventoryItemSearch").PressSequentiallyAsync("glo");
        await boss.Locator("#InventoryItemSearchList [role=option]", new() { HasText = "glo" }).First.ClickAsync();
        await boss.Locator("main button[type=submit]").ClickAsync();
        await boss.WaitForURLAsync(url => !url.EndsWith("/stock"));
        await using (var context = CreateContext()) Assert.NotNull((await context.Medications.SingleAsync(m => m.Id == medication.Id)).InventoryItemId);

        var problems = new List<string>();
        await boss.SetViewportSizeAsync(390, 844);
        foreach (var url in new[] { "/doctors", $"/doctors/{doctor.Id}", "/nurses", "/hr", "/hr/leave", "/medications", $"/medications/{medication.Id}/stock", "/inventory/items", "/supply-chain/suppliers",
                     "/supply-chain/purchase-orders/create", "/facilities/equipment", "/facilities/maintenance", "/quality", "/quality/feedback", "/billing/charge-items", $"/billing/invoices?patientId={jane.Id}" })
        {
            await boss.GotoAsync(url);
            if (await IsTooWideAsync(boss)) problems.Add($"{url} scrolls sideways on a phone");
        }
        AssertNone(_problems.Concat(problems));
    }

    [BrowserFact]
    public async Task Lists_Documents_AndTheBell()
    {
        var doctor = await AddStaffAsync("dr.banda", UserRoles.Doctor);
        await AddStaffAsync("pharmacist", UserRoles.Pharmacist);
        var medication = await AddAsync(TestFixtures.CreateMedication());
        var panel = await AddAsync(TestFixtures.CreateLabOrderPanel());
        var jane = await AddAsync(TestFixtures.CreatePatient(firstName: "Jane"));
        for (var i = 0; i < 27; i++) await AddAsync(TestFixtures.CreatePatient(firstName: "Common"));
        var encounter = await AddAsync(TestFixtures.CreateEncounter(patientId: jane.Id, attendingDoctorId: doctor.Id));
        var prescription = await AddAsync(TestFixtures.CreatePrescription(encounterId: encounter.Id, patientId: jane.Id, prescribedByUserId: doctor.Id, medicationId: medication.Id));
        var lab = await AddAsync(TestFixtures.CreateLabOrder(encounterId: encounter.Id, patientId: jane.Id, orderedByUserId: doctor.Id, panelId: panel.Id));
        await AddAsync(TestFixtures.CreateLabResult(orderId: lab.Id, recordedByUserId: doctor.Id));
        var imaging = await AddAsync(TestFixtures.CreateImagingRequest(encounterId: encounter.Id, patientId: jane.Id, requestedByUserId: doctor.Id));
        await AddAsync(TestFixtures.CreateImagingReport(requestId: imaging.Id, radiologyUserId: doctor.Id));

        // Searching, sorting and paging go together.
        var banda = await SignInPageAsync("dr.banda");
        await banda.GotoAsync("/patients");
        await banda.FillAsync("#listText", "common");
        await banda.GetByRole(AriaRole.Button, new() { Name = "Search", Exact = true }).ClickAsync();
        await banda.GetByRole(AriaRole.Link, new() { Name = "MRN" }).ClickAsync();
        await Expect(banda.Locator("th[aria-sort=ascending]")).ToContainTextAsync("MRN");
        await banda.GetByRole(AriaRole.Link, new() { Name = "Next" }).ClickAsync();
        await Expect(banda.Locator("tbody tr")).ToHaveCountAsync(2);
        await Expect(banda.Locator("#listText")).ToHaveValueAsync("common");

        // A new encounter asks for the patient by name, and lists that patient's appointments.
        await banda.GotoAsync("/encounters/create");
        await banda.Locator("#PatientSearch").PressSequentiallyAsync("Jane");
        await banda.Locator("[role=listbox] [role=option]", new() { HasText = "Jane" }).First.ClickAsync();
        await Expect(banda.GetByText("No appointments found for this patient.")).ToBeAttachedAsync();
        await banda.SelectOptionAsync("#AttendingDoctorId", doctor.Id.ToString());
        await banda.Locator("main button[type=submit]").ClickAsync();
        await Expect(banda.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Clinical Encounter");

        var pharmacist = await SignInPageAsync("pharmacist", phone: true);
        await Expect(pharmacist.Locator(".attention-badge")).ToHaveTextAsync("1");
        await pharmacist.Locator(".attention-btn").ClickAsync();
        Assert.False(await IsTooWideAsync(pharmacist));
        await pharmacist.GetByRole(AriaRole.Link, new() { Name = "Prescriptions to dispense" }).ClickAsync();
        await Expect(pharmacist.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Dispense Queue");

        var problems = new List<string>();
        await banda.SetViewportSizeAsync(390, 844);
        foreach (var url in new[]
                 {
                     "/patients?text=common", $"/lab/orders/{lab.Id}", $"/lab/orders/{lab.Id}/report", $"/imaging/{imaging.Id}", $"/imaging/{imaging.Id}/report",
                     $"/prescriptions/{prescription.Id}/print", $"/encounters/{encounter.Id}", $"/encounters/{encounter.Id}/summary", "/encounters/create"
                 })
        {
            await banda.GotoAsync(url);
            if (await IsTooWideAsync(banda)) problems.Add($"{url} scrolls sideways on a phone");
        }
        AssertNone(_problems.Concat(problems));
    }

    /// <summary>The bell with its two parts, the history, and what people and the hospital choose.</summary>
    [BrowserFact]
    public async Task Notifications_AreOpened_FromTheBell_AndTheHospitalChoosesItsMessages()
    {
        await AddStaffAsync("boss", UserRoles.Admin);
        var pharmacist = await AddStaffAsync("pharmacist", UserRoles.Pharmacist);
        var record = await AddAsync(TestFixtures.CreatePatient());
        var account = await AddStaffAsync("jane", UserRoles.Patient, record.Id);
        for (var i = 1; i <= 7; i++)
            await AddAsync(new Notification
            {
                UserId = account.Id, Kind = NotificationKind.AppointmentReminder, SubjectId = Guid.NewGuid(), AboutUtc = DateTime.UtcNow.AddHours(i), EventKey = $"{i}", CreatedAtUtc = DateTime.UtcNow.AddMinutes(-i)
            });
        await AddAsync(new Notification { UserId = pharmacist.Id, Kind = NotificationKind.StockShortage, EventKey = "1", CreatedAtUtc = DateTime.UtcNow });

        // A patient on a phone: only what happened to them, and no number of work.
        var jane = await SignInPageAsync("jane", phone: true);
        var bell = jane.Locator(".attention-btn");
        await Expect(jane.Locator(".attention-dot")).ToBeVisibleAsync();
        await Expect(jane.Locator(".attention-badge")).ToBeHiddenAsync();
        await Expect(bell).ToHaveAttributeAsync("aria-label", "Unread notifications: 7");
        await bell.ClickAsync();
        await Expect(jane.Locator(".attention-menu .notification-item")).ToHaveCountAsync(5);
        await Expect(jane.Locator(".attention-menu")).Not.ToContainTextAsync("Waiting for you");
        Assert.False(await IsTooWideAsync(jane));
        await jane.Locator(".attention-menu .notification-item").First.ClickAsync();
        await Expect(jane.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("My Appointments");
        await Expect(bell).ToHaveAttributeAsync("aria-label", "Unread notifications: 6");

        await bell.ClickAsync();
        await jane.GetByRole(AriaRole.Link, new() { Name = "See all, 6 unread" }).ClickAsync();
        await Expect(jane.Locator(".notification-list li")).ToHaveCountAsync(7);
        Assert.False(await IsTooWideAsync(jane));
        await jane.GetByRole(AriaRole.Button, new() { Name = "Mark as read: " }).First.ClickAsync();
        await Expect(jane.Locator(".page-header-subtitle")).ToHaveTextAsync("5 unread");
        await jane.GetByRole(AriaRole.Button, new() { Name = "Mark all as read" }).ClickAsync();
        await Expect(jane.Locator(".page-header-subtitle")).ToHaveTextAsync("You have read everything");
        await Expect(jane.Locator(".attention-dot")).ToBeHiddenAsync();

        await jane.GetByRole(AriaRole.Link, new() { Name = "Choose what you get" }).ClickAsync();
        await jane.GetByLabel("My appointment is soon").UncheckAsync();
        await jane.GetByLabel("By text message").UncheckAsync();
        await jane.GetByRole(AriaRole.Button, new() { Name = "Save choices" }).ClickAsync();
        await Expect(jane.GetByLabel("My appointment is soon")).Not.ToBeCheckedAsync();
        await Expect(jane.GetByLabel("By text message")).Not.ToBeCheckedAsync();
        await Expect(jane.GetByLabel("By email")).ToBeCheckedAsync();
        Assert.False(await IsTooWideAsync(jane));

        // Staff: the number is still the work alone.
        var staff = await SignInPageAsync("pharmacist");
        await Expect(staff.Locator(".attention-dot")).ToBeVisibleAsync();
        await Expect(staff.Locator(".attention-badge")).ToBeHiddenAsync();

        // The hospital: without a mail server nothing can be switched on, but the words can be looked at and changed.
        var boss = await SignInPageAsync("boss", phone: true);
        await boss.GotoAsync("/settings/messages");
        await Expect(boss.GetByText("Email is not set up on this server")).ToBeVisibleAsync();
        await Expect(boss.GetByLabel("Appointment booked: email")).ToBeDisabledAsync();
        Assert.False(await IsTooWideAsync(boss));
        await boss.Locator("summary").First.ClickAsync();
        await boss.Locator("#subject-Email-AppointmentBooked").FillAsync("See you soon at {hospital}");
        await boss.Locator("details[open] button[type=submit]").ClickAsync();
        await Expect(boss.Locator("summary").First).ToContainTextAsync("own words");
        await boss.Locator("summary").First.ClickAsync();
        await boss.GetByRole(AriaRole.Button, new() { Name = "Use the built-in words" }).ClickAsync();
        await Expect(boss.Locator("summary").First).Not.ToContainTextAsync("own words");
        await boss.GotoAsync("/messages");
        await Expect(boss.GetByText("Nothing has been sent yet.")).ToBeVisibleAsync();
        AssertNone(_problems);
    }
}
