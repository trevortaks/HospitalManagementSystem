using HospitalMS.Data.Persistence;
using HospitalMS.Tests.IntegrationTests;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace HospitalMS.Tests.Performance;

/// <summary>
/// A hospital with four times the records must not cost four times the rows. Unlike a time, that is the same on every machine,
/// so this always runs and stops a page from loading whole tables again.
/// </summary>
public sealed class PageCostTests
{
    /// <summary>Reports that go through every open invoice, or every invoice of the period, and say so in PERFORMANCE.md.</summary>
    private static readonly string[] GrowWithTheirSubject = ["Balances report", "Revenue report"];

    private sealed class Hospital(HospitalSize size) : WebWorkflow
    {
        private readonly DatabaseMeter _meter = new();

        protected override void ConfigureApi(IWebHostBuilder host) => host.UseSetting("Messages:Worker", "false").ConfigureTestServices(services =>
            services.ConfigureDbContext<HospitalDbContext>(options => options.AddInterceptors(_meter)));

        public async Task<Dictionary<string, (int Queries, int Rows)>> MeasureAsync()
        {
            await InitializeAsync();
            try
            {
                _ = Service<HospitalDbContext>(); // starting the API creates the tables
                var hospital = new SyntheticHospital(size);
                await using (var context = CreateContext()) await hospital.LoadAsync(context);
                var costs = new Dictionary<string, (int, int)>();
                foreach (var pages in MeasuredPages.Of(hospital).GroupBy(p => p.User))
                {
                    var browser = await SignInAsync(pages.Key);
                    foreach (var (_, name, url) in pages)
                    {
                        await browser.OpenAsync(url); // what is read once and kept
                        _meter.Reset();
                        await browser.OpenAsync(url);
                        costs[name] = _meter.Reading;
                    }
                }
                return costs;
            }
            finally { await DisposeAsync(); }
        }
    }

    [PostgresFact]
    public async Task Pages_DoNotReadMore_WhenThereIsMore()
    {
        // Already more than one page of everything in the smaller one. The staff stays the same: forms offer all of them.
        var few = new HospitalSize(Patients: 200, Staff: 120, Visits: 300, History: 40, Catalogue: 60);
        var some = new Hospital(few).MeasureAsync();
        var more = new Hospital(few with { Patients = 800, Visits = 1200, History = 160, Catalogue = 240 }).MeasureAsync();
        await Task.WhenAll(some, more);

        var problems = new List<string>();
        foreach (var (name, (queries, rows)) in await more)
        {
            var before = (await some)[name];
            if (queries > before.Queries) problems.Add($"{name}: {before.Queries} queries, then {queries}");
            // Four times would be the whole table; a few rows more are chance, such as which records fall on this page.
            if (rows > before.Rows * 1.3 + 25 && !GrowWithTheirSubject.Contains(name)) problems.Add($"{name}: {before.Rows} rows, then {rows}");
        }
        Assert.True(problems.Count == 0, string.Join('\n', problems));
    }
}
