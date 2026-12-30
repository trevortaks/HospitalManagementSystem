using HospitalMS.Business.Models;
using HospitalMS.Common.Money;
using HospitalMS.Data.Persistence;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace HospitalMS.Business.Services;

/// <summary>The tariffs of medical aids: what they pay for which code.</summary>
public interface ITariffService
{
    Task<IReadOnlyList<TariffScheduleResponse>> GetSchedulesAsync(CancellationToken cancellationToken = default);
    Task<TariffScheduleResponse?> GetScheduleAsync(Guid id, CancellationToken cancellationToken = default);
    Task<TariffScheduleResponse> CreateScheduleAsync(SaveTariffScheduleRequest request, CancellationToken cancellationToken = default);
    Task<TariffScheduleResponse> UpdateScheduleAsync(Guid id, SaveTariffScheduleRequest request, CancellationToken cancellationToken = default);
    Task DeleteScheduleAsync(Guid id, CancellationToken cancellationToken = default);
    Task<PagedResult<TariffItemResponse>> SearchItemsAsync(Guid scheduleId, string? section, ListQuery list, CancellationToken cancellationToken = default);
    /// <summary>Replaces one section of the schedule by the codes of a file, or changes nothing.</summary>
    Task<TariffImportResult> ImportAsync(Guid scheduleId, ImportTariffRequest request, CancellationToken cancellationToken = default);
    /// <summary>Makes charge items of the hospital out of codes. What the hospital charges already is left alone.</summary>
    Task<AddTariffChargesResult> AddChargeItemsAsync(Guid scheduleId, AddTariffChargesRequest request, CancellationToken cancellationToken = default);
}

public sealed class TariffService(HospitalDbContext dbContext) : ITariffService
{
    public const int MaxFileBytes = 10 * 1024 * 1024;

    public async Task<IReadOnlyList<TariffScheduleResponse>> GetSchedulesAsync(CancellationToken cancellationToken = default)
    {
        var schedules = await dbContext.TariffSchedules.AsNoTracking().OrderByDescending(s => s.EffectiveFrom).ThenBy(s => s.Name).ToListAsync(cancellationToken);
        return await DescribeAsync(schedules, cancellationToken);
    }

    public async Task<TariffScheduleResponse?> GetScheduleAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var schedule = await dbContext.TariffSchedules.AsNoTracking().Where(s => s.Id == id).ToListAsync(cancellationToken);
        return (await DescribeAsync(schedule, cancellationToken)).SingleOrDefault();
    }

    private async Task<IReadOnlyList<TariffScheduleResponse>> DescribeAsync(List<TariffSchedule> schedules, CancellationToken cancellationToken)
    {
        var ids = schedules.Select(s => s.Id).ToList();
        var counts = (await dbContext.TariffItems.Where(i => ids.Contains(i.ScheduleId)).GroupBy(i => new { i.ScheduleId, i.Section })
            .Select(g => new { g.Key.ScheduleId, g.Key.Section, Count = g.Count() }).ToListAsync(cancellationToken)).ToLookup(c => c.ScheduleId);
        var insurers = (await dbContext.InsuranceProviders.SelectMany(p => p.Tariffs, (p, t) => new { t.TariffScheduleId, p.Name })
            .ToListAsync(cancellationToken)).OrderBy(p => p.Name).ToLookup(p => p.TariffScheduleId, p => p.Name);
        var currency = await dbContext.GetCurrencyAsync(cancellationToken);
        return [.. schedules.Select(s => new TariffScheduleResponse(
            s.Id, s.Version, s.Name, s.Currency, s.EffectiveFrom, s.ExchangeRate, s.ExchangeRateSetAtUtc, s.Plans, s.LastImport,
            counts[s.Id].ToDictionary(c => c.Section, c => c.Count), s.Rate(currency) is null, [.. insurers[s.Id]]))];
    }

    public async Task<TariffScheduleResponse> CreateScheduleAsync(SaveTariffScheduleRequest request, CancellationToken cancellationToken = default)
    {
        var schedule = new TariffSchedule { Name = "", Currency = "" };
        await ApplyAsync(schedule, request, cancellationToken);
        dbContext.TariffSchedules.Add(schedule);
        await dbContext.SaveChangesAsync(cancellationToken);
        return (await GetScheduleAsync(schedule.Id, cancellationToken))!;
    }

    public async Task<TariffScheduleResponse> UpdateScheduleAsync(Guid id, SaveTariffScheduleRequest request, CancellationToken cancellationToken = default)
    {
        var schedule = await FindAsync(id, cancellationToken);
        if (schedule.Version != request.Version) throw new InvalidOperationException("Somebody else changed this tariff in the meantime. Look at it again before you save.");
        await ApplyAsync(schedule, request, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
        return (await GetScheduleAsync(id, cancellationToken))!;
    }

    private async Task ApplyAsync(TariffSchedule schedule, SaveTariffScheduleRequest request, CancellationToken cancellationToken)
    {
        var name = FinanceRules.Text(request.Name, 100) ?? throw new ArgumentException("Enter a name, for example \"PSMAS October 2024\".");
        if (request.Currency is null || !HospitalCurrency.All.ContainsKey(request.Currency)) throw new ArgumentException("Choose the currency of the tariff.");
        if (request.EffectiveFrom == default) throw new ArgumentException("Enter the day from which the tariff counts.");
        if (request.ExchangeRate is { } rate && (rate < 0.000001m || rate >= 1_000_000_000m || rate != Math.Round(rate, 6)))
            throw new ArgumentException("The exchange rate must be more than zero, with at most six decimals.");
        if (await dbContext.TariffSchedules.AnyAsync(s => s.Id != schedule.Id && s.Name.ToLower() == name.ToLower(), cancellationToken))
            throw new ArgumentException($"There is a tariff called \"{name}\" already.");

        if (request.EffectiveFrom != schedule.EffectiveFrom && await dbContext.InsuranceProviders
                .Where(p => p.Tariffs.Any(t => t.TariffScheduleId == schedule.Id)
                    && p.Tariffs.Any(t => t.TariffScheduleId != schedule.Id && t.TariffSchedule.EffectiveFrom == request.EffectiveFrom))
                .Select(p => p.Name).FirstOrDefaultAsync(cancellationToken) is { } insurer)
            throw new ArgumentException($"{insurer} has another tariff that counts from that day.");

        // The day says how old the rate is, so it moves only with the rate.
        if (request.ExchangeRate != schedule.ExchangeRate) schedule.ExchangeRateSetAtUtc = request.ExchangeRate is null ? null : DateTime.UtcNow;
        (schedule.Name, schedule.Currency, schedule.EffectiveFrom, schedule.ExchangeRate) = (name, request.Currency, request.EffectiveFrom, request.ExchangeRate);
    }

    public async Task DeleteScheduleAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var schedule = await FindAsync(id, cancellationToken);
        if (await dbContext.InsuranceProviders.Where(p => p.Tariffs.Any(t => t.TariffScheduleId == id)).Select(p => p.Name).FirstOrDefaultAsync(cancellationToken) is { } name)
            throw new InvalidOperationException($"{name} pays by this tariff. Take it away there first.");
        dbContext.TariffSchedules.Remove(schedule); // its codes go with it; filed claims keep their own copy
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<PagedResult<TariffItemResponse>> SearchItemsAsync(Guid scheduleId, string? section, ListQuery list, CancellationToken cancellationToken = default)
    {
        var schedule = await FindAsync(scheduleId, cancellationToken);
        var rate = schedule.Rate(await dbContext.GetCurrencyAsync(cancellationToken));
        var query = dbContext.TariffItems.AsNoTracking().Where(i => i.ScheduleId == scheduleId);
        if (!string.IsNullOrEmpty(section)) query = query.Where(i => i.Section == section);
        foreach (var word in Paging.Words(list.Text))
            query = query.Where(i => i.Code.Contains(word) || i.Description.ToLower().Contains(word)
                || (i.Continues != null && i.Continues.ToLower().Contains(word)) || (i.Category != null && i.Category.ToLower().Contains(word)));

        var sorted = list.Sort switch
        {
            "description" => query.By(i => i.Description, list.Desc),
            "category" => query.By(i => i.Category, list.Desc).Then(i => i.Code, false),
            "amount" => query.By(i => i.Amount, list.Desc),
            _ => query.By(i => i.Code, list.Desc).Then(i => i.Section, false)
        };
        return await sorted.ToPageAsync(list.Page, list.PageSize, i => new TariffItemResponse(
            i.Id, i.Section, i.Code, i.Description, i.Continues, i.Category, i.Amount, i.Note, i.PlanAmounts,
            i.Amount is { } a && rate is { } r ? Math.Round(a / r, 2, MidpointRounding.AwayFromZero) : null), cancellationToken);
    }

    public async Task<TariffImportResult> ImportAsync(Guid scheduleId, ImportTariffRequest request, CancellationToken cancellationToken = default)
    {
        if (!TariffSection.All.Contains(request.Section)) throw new ArgumentException("Choose which list the file is.");
        if (request.Content is not { Length: > 0 }) throw new ArgumentException("Choose a file.");
        if (request.Content.Length > MaxFileBytes) throw new ArgumentException($"The file can be at most {MaxFileBytes / 1024 / 1024} MB.");
        var section = request.Section!;
        var fileName = Path.GetFileName(request.FileName ?? "");
        var file = TariffFile.Read(request.Content, fileName);

        await using var transaction = await dbContext.BeginLockedAsync([$"tariff:{scheduleId}"], cancellationToken);
        var schedule = await FindAsync(scheduleId, cancellationToken);
        var old = dbContext.TariffItems.Where(i => i.ScheduleId == scheduleId && i.Section == section);
        if (dbContext.Database.IsRelational()) await old.ExecuteDeleteAsync(cancellationToken);
        else dbContext.TariffItems.RemoveRange(await old.ToListAsync(cancellationToken));

        dbContext.TariffItems.AddRange(file.Rows.Select(r => new TariffItem
        {
            ScheduleId = scheduleId, Section = section, Code = r.Code, Description = r.Description, Continues = r.Continues,
            Category = r.Category, Amount = r.Amount, Note = r.Note, PlanAmounts = r.PlanAmounts
        }));
        schedule.Plans = [.. schedule.Plans.Concat(file.Plans).Distinct(StringComparer.OrdinalIgnoreCase)];
        var summary = $"{section}: {file.Rows.Count} codes from {fileName}";
        schedule.LastImport = summary.Length <= 500 ? summary : summary[..500];
        await dbContext.SaveChangesAsync(cancellationToken);
        if (transaction is not null) await transaction.CommitAsync(cancellationToken);

        return new TariffImportResult(file.Rows.Count, file.Rows.Count(r => r.Amount is null),
            [.. file.Rows.GroupBy(r => r.Code).Where(g => g.Count() > 1).Select(g => g.Key).Order(StringComparer.Ordinal)], file.Remarks);
    }

    public async Task<AddTariffChargesResult> AddChargeItemsAsync(Guid scheduleId, AddTariffChargesRequest request, CancellationToken cancellationToken = default)
    {
        if (request.ItemIds is not { Count: > 0 and <= 100 }) throw new ArgumentException("Tick between 1 and 100 codes.");
        if (request.MarkupPercent is < 0 or > 1000) throw new ArgumentException("The addition must be between 0 and 1000 percent.");
        await using var transaction = await dbContext.BeginLockedAsync(["tariff:charge-items"], cancellationToken);
        var schedule = await FindAsync(scheduleId, cancellationToken);
        if (schedule.Rate(await dbContext.GetCurrencyAsync(cancellationToken)) is not { } rate)
            throw new InvalidOperationException("Enter the exchange rate of this tariff first.");

        var items = await dbContext.TariffItems.AsNoTracking().Where(i => i.ScheduleId == scheduleId && request.ItemIds.Contains(i.Id))
            .OrderBy(i => i.Code).ThenBy(i => i.Id).ToListAsync(cancellationToken);
        var codes = items.Select(i => i.Code).ToList();
        var taken = (await dbContext.ChargeItems.Where(c => codes.Contains(c.Code)).Select(c => c.Code).ToListAsync(cancellationToken)).ToHashSet();
        var skipped = new List<string>();
        var added = 0;
        foreach (var item in items)
        {
            if (item.Amount is not { } amount) { skipped.Add($"{item.Code} has no amount in the tariff. Add it under Charge Items with your own price."); continue; }
            if (!taken.Add(item.Code)) { skipped.Add($"{item.Code} is a charge item already."); continue; }
            var description = item.Continues is null ? item.Description : $"{item.Continues}: {item.Description.TrimStart('-', '–', ' ')}";
            dbContext.ChargeItems.Add(new ChargeItem
            {
                Code = item.Code,
                Description = description.Length <= 500 ? description : description[..500],
                Category = item.Category is { Length: > 100 } c ? c[..100] : item.Category,
                UnitPrice = Math.Round(amount / rate * (1 + request.MarkupPercent / 100), 2, MidpointRounding.AwayFromZero),
                TariffSection = item.Section, TariffCode = item.Code, TariffName = item.Description
            });
            added++;
        }
        await dbContext.SaveChangesAsync(cancellationToken);
        if (transaction is not null) await transaction.CommitAsync(cancellationToken);
        return new AddTariffChargesResult(added, skipped);
    }

    private async Task<TariffSchedule> FindAsync(Guid id, CancellationToken cancellationToken) =>
        await dbContext.TariffSchedules.FindAsync([id], cancellationToken) ?? throw new KeyNotFoundException($"Tariff '{id}' not found.");
}
