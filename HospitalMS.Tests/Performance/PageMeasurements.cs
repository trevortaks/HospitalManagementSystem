using System.Diagnostics;
using System.Text;
using HospitalMS.Data.Persistence;
using HospitalMS.Tests.IntegrationTests;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace HospitalMS.Tests.Performance;

/// <summary>Runs only when HOSPITALMS_TEST_PERFORMANCE names the file for the measurements (see TESTING.md).</summary>
public sealed class PerformanceFactAttribute : FactAttribute
{
    public const string Variable = "HOSPITALMS_TEST_PERFORMANCE";
    public static readonly string? File = Environment.GetEnvironmentVariable(Variable) is { Length: > 0 } value ? value : null;

    public PerformanceFactAttribute()
    {
        if (PostgresDatabase.Server is null || File is null) Skip = $"Set {PostgresDatabase.Variable} and {Variable} to run this test.";
    }
}

/// <summary>Opens the pages that people use most in a large invented hospital and writes down what each costs.</summary>
public sealed class PageMeasurements : WebWorkflow
{
    private const int Runs = 11;

    /// <summary>.NET compiles code better after some thirty calls. Without waiting for that, whatever comes later in the list looks faster.</summary>
    private const int Warmups = 35;
    private static readonly TimeSpan LongestWarmup = TimeSpan.FromSeconds(1.5);

    private readonly DatabaseMeter _meter = new();

    protected override void ConfigureApi(IWebHostBuilder host) => host.UseSetting("Messages:Worker", "false").ConfigureTestServices(services =>
        services.ConfigureDbContext<HospitalDbContext>(options => options.AddInterceptors(_meter)));

    [PerformanceFact]
    public async Task WriteDownWhatPagesCost()
    {
        _ = Service<HospitalDbContext>(); // starting the API creates the tables
        var hospital = new SyntheticHospital(HospitalSize.Large);
        var loading = Stopwatch.StartNew();
        await using (var context = CreateContext()) await hospital.LoadAsync(context);
        var report = new StringBuilder($"{HospitalSize.Large}, loaded in {loading.Elapsed.TotalSeconds:0} s\n\n")
            .AppendLine("| Page | Median ms | Slowest ms | Queries | Rows read | Page KB |").AppendLine("| --- | ---: | ---: | ---: | ---: | ---: |");
        var details = new StringBuilder();

        foreach (var pages in MeasuredPages.Of(hospital).GroupBy(p => p.User))
        {
            var browser = await SignInAsync(pages.Key);
            foreach (var (_, name, url) in pages)
            {
                var warmup = Stopwatch.StartNew();
                for (var i = 0; i < Warmups && (i < 3 || warmup.Elapsed < LongestWarmup); i++) await browser.OpenAsync(url);
                var times = new List<double>();
                var length = 0;
                for (var i = 0; i < Runs; i++)
                {
                    _meter.Reset();
                    var watch = Stopwatch.StartNew();
                    length = (await browser.OpenAsync(url)).Length;
                    times.Add(watch.Elapsed.TotalMilliseconds);
                }
                times.Sort();
                var (queries, rows) = _meter.Reading;
                report.AppendLine($"| {name} | {times[Runs / 2]:0} | {times[^1]:0} | {queries} | {rows:N0} | {length / 1024:N0} |");
                details.AppendLine($"\n{name}");
                foreach (var (read, sql) in _meter.Commands.OrderByDescending(c => c.Rows).Take(3)) details.AppendLine($"  {read,7}  {sql.ReplaceLineEndings(" ")}");
            }
        }
        await System.IO.File.WriteAllTextAsync(PerformanceFactAttribute.File!, report.ToString() + details);
    }
}
