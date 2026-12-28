using HospitalMS.Business.Models;
using HospitalMS.Data.Persistence;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace HospitalMS.Business.Services;

/// <summary>The prices of automatic charges, and the charges that need a decision.</summary>
public interface IVisitChargeService
{
    Task<PagedResult<AutomaticPriceRow>> GetPricesAsync(string source, string? text, int page, CancellationToken cancellationToken = default);
    /// <summary>Saves all changes or none.</summary>
    Task SetPricesAsync(string source, IReadOnlyList<AutomaticPriceChange> changes, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<OpenChargeResponse>> GetOpenAsync(CancellationToken cancellationToken = default);
    /// <summary>Puts a charge without an invoice on the draft of its visit, at today's price.</summary>
    Task<Guid> BillAsync(Guid id, Guid userId, CancellationToken cancellationToken = default);
    /// <summary>Accounts decided that nothing is charged, or dealt with it on the invoice.</summary>
    Task DismissAsync(Guid id, CancellationToken cancellationToken = default);
}

public sealed class VisitChargeService(HospitalDbContext dbContext) : IVisitChargeService
{
    private const int PageSize = 50;
    private const int MaxRows = 500;

    private sealed record Priced(string Key, string Name, string? Detail);

    private static void CheckSource(string source)
    {
        if (!ChargeSource.All.Contains(source)) throw new ArgumentException("Choose what the prices are for.");
    }

    public async Task<PagedResult<AutomaticPriceRow>> GetPricesAsync(string source, string? text, int page, CancellationToken cancellationToken = default)
    {
        CheckSource(source);
        page = Math.Clamp(page, 1, 10_000);
        text = text?.Trim().ToLowerInvariant();
        var (rows, total) = source switch
        {
            ChargeSource.Consultation => Fixed(EncounterType.All),
            ChargeSource.Imaging => Fixed(ImagingModality.All),
            ChargeSource.Accommodation => Fixed(WardType.All),
            ChargeSource.Lab => await PageAsync(dbContext.LabOrderPanels
                .Where(p => p.IsActive && (text == null || text == "" || p.Name.ToLower().Contains(text) || p.Code.ToLower().Contains(text)))
                .OrderBy(p => p.Name).ThenBy(p => p.Id).Select(p => new { p.Id, p.Name, Detail = (string?)p.Code }), p => new Priced(p.Id.ToString(), p.Name, p.Detail)),
            _ => await PageAsync(dbContext.Medications
                .Where(m => m.IsActive && (text == null || text == "" || m.GenericName.ToLower().Contains(text) || (m.BrandName != null && m.BrandName.ToLower().Contains(text))))
                .OrderBy(m => m.GenericName).ThenBy(m => m.Strength).ThenBy(m => m.Id)
                .Select(m => new { m.Id, m.GenericName, m.Strength, m.Form, m.BrandName }),
                m => new Priced(m.Id.ToString(), $"{m.GenericName} {m.Strength}".Trim(), m.BrandName is null ? m.Form : $"{m.Form}, {m.BrandName}"))
        };

        var keys = rows.Select(r => r.Key).ToArray();
        var prices = await dbContext.AutomaticPrices.AsNoTracking().Where(p => p.Source == source && keys.Contains(p.SourceKey))
            .Select(p => new { p.SourceKey, p.ChargeItem.Code, p.ChargeItem.Description, p.ChargeItem.UnitPrice, p.ChargeItem.IsActive })
            .ToDictionaryAsync(p => p.SourceKey, cancellationToken);
        return new PagedResult<AutomaticPriceRow>([.. rows.Select(r =>
        {
            var p = prices.GetValueOrDefault(r.Key);
            return new AutomaticPriceRow(r.Key, r.Name, r.Detail, p?.Code, p?.Description, p?.UnitPrice, p?.IsActive ?? true);
        })], total, page, PageSize);

        (IReadOnlyList<Priced>, int) Fixed(string[] names) => ([.. names.Select(n => new Priced(n, n, null))], names.Length);

        async Task<(IReadOnlyList<Priced>, int)> PageAsync<T>(IQueryable<T> query, Func<T, Priced> map)
        {
            var count = await query.CountAsync(cancellationToken);
            var items = await query.Skip((page - 1) * PageSize).Take(PageSize).ToListAsync(cancellationToken);
            return ([.. items.Select(map)], count);
        }
    }

    public async Task SetPricesAsync(string source, IReadOnlyList<AutomaticPriceChange> changes, CancellationToken cancellationToken = default)
    {
        CheckSource(source);
        if (changes.Count > PageSize) throw new ArgumentException($"Save at most {PageSize} prices at a time.");
        if (changes.Select(c => c.SourceKey).Distinct().Count() != changes.Count) throw new ArgumentException("Each price can be given once.");

        await using var transaction = await dbContext.BeginLockedAsync([$"prices:{source}"], cancellationToken);
        var keys = changes.Select(c => c.SourceKey).ToArray();
        await CheckKeysAsync(source, keys, cancellationToken);
        var current = await dbContext.AutomaticPrices.Include(p => p.ChargeItem)
            .Where(p => p.Source == source && keys.Contains(p.SourceKey)).ToDictionaryAsync(p => p.SourceKey, cancellationToken);
        var codes = changes.Select(c => c.ChargeItemCode?.Trim().ToUpper()).Where(c => !string.IsNullOrEmpty(c)).Distinct().ToArray();
        var items = await dbContext.ChargeItems.AsNoTracking().Where(i => codes.Contains(i.Code.ToUpper())).ToListAsync(cancellationToken);

        foreach (var change in changes)
        {
            var price = current.GetValueOrDefault(change.SourceKey);
            if ((price?.ChargeItem.Code ?? "") != (change.Previous ?? ""))
                throw new InvalidOperationException("Someone else changed these prices at the same time. Nothing was saved; look at them again.");

            var code = change.ChargeItemCode?.Trim();
            if (string.IsNullOrEmpty(code))
            {
                if (price is not null) dbContext.AutomaticPrices.Remove(price);
                continue;
            }
            var item = items.FirstOrDefault(i => i.Code == code)
                ?? items.FirstOrDefault(i => string.Equals(i.Code, code, StringComparison.OrdinalIgnoreCase))
                ?? throw new ArgumentException($"There is no charge item with the code \"{code}\".");
            if (item.Id == price?.ChargeItemId) continue;
            if (!item.IsActive) throw new ArgumentException($"Charge item {item.Code} is inactive.");
            if (price is null)
                dbContext.AutomaticPrices.Add(new AutomaticPrice { Source = source, SourceKey = change.SourceKey, ChargeItemId = item.Id });
            else
                (price.ChargeItemId, price.UpdatedAtUtc) = (item.Id, DateTime.UtcNow);
        }
        await dbContext.SaveChangesAsync(cancellationToken);
        if (transaction is not null) await transaction.CommitAsync(cancellationToken);
    }

    private async Task CheckKeysAsync(string source, string[] keys, CancellationToken cancellationToken)
    {
        bool known;
        if (source == ChargeSource.Consultation) known = keys.All(EncounterType.All.Contains);
        else if (source == ChargeSource.Imaging) known = keys.All(ImagingModality.All.Contains);
        else if (source == ChargeSource.Accommodation) known = keys.All(WardType.All.Contains);
        else
        {
            var ids = keys.Select(k => Guid.TryParse(k, out var id) && id.ToString() == k ? id : Guid.Empty).ToArray();
            var found = source == ChargeSource.Lab
                ? await dbContext.LabOrderPanels.CountAsync(p => ids.Contains(p.Id), cancellationToken)
                : await dbContext.Medications.CountAsync(m => ids.Contains(m.Id), cancellationToken);
            known = found == ids.Length;
        }
        if (!known) throw new ArgumentException("One of these no longer exists. Load the page again.");
    }

    public async Task<IReadOnlyList<OpenChargeResponse>> GetOpenAsync(CancellationToken cancellationToken = default)
    {
        var rows = await dbContext.VisitCharges.AsNoTracking()
            .Where(c => c.Status == VisitChargeStatus.Open || c.Status == VisitChargeStatus.CancelledAfterIssue)
            .OrderBy(c => c.CreatedAtUtc).Take(MaxRows)
            .Select(c => new
            {
                c.Id, c.Source, c.Description, c.Quantity, c.PatientId, c.Patient.FirstName, c.Patient.LastName, c.Patient.MedicalRecordNumber,
                c.CreatedAtUtc, c.Status, c.InvoiceId, InvoiceNumber = c.Invoice == null ? null : c.Invoice.InvoiceNumber,
                Price = dbContext.AutomaticPrices.Where(p => p.Source == c.Source && p.SourceKey == c.PriceKey && p.ChargeItem.IsActive)
                    .Select(p => new { p.ChargeItem.Code, p.ChargeItem.UnitPrice }).FirstOrDefault()
            })
            .ToListAsync(cancellationToken);
        return [.. rows.Select(c => new OpenChargeResponse(
            c.Id, c.Source, c.Description, c.Quantity, c.PatientId, $"{c.FirstName} {c.LastName}", c.MedicalRecordNumber,
            c.CreatedAtUtc, c.Status == VisitChargeStatus.CancelledAfterIssue, c.InvoiceId, c.InvoiceNumber, c.Price?.Code, c.Price?.UnitPrice))];
    }

    public Task<Guid> BillAsync(Guid id, Guid userId, CancellationToken cancellationToken = default) => DecideAsync(id, async (charge, visit) =>
    {
        if (charge.Status != VisitChargeStatus.Open) throw new InvalidOperationException("This charge has already been dealt with.");
        var price = await dbContext.FindPriceAsync(charge, cancellationToken)
            ?? throw new InvalidOperationException("There is no price for this yet. Ask an administrator to set it under Automatic Charges.");
        await dbContext.BillAsync(charge, price, visit, userId, cancellationToken);
        return charge.InvoiceId!.Value;
    }, cancellationToken);

    public Task DismissAsync(Guid id, CancellationToken cancellationToken = default) => DecideAsync(id, (charge, _) =>
    {
        if (charge.Status is not (VisitChargeStatus.Open or VisitChargeStatus.CancelledAfterIssue))
            throw new InvalidOperationException("This charge has already been dealt with.");
        charge.Status = VisitChargeStatus.Removed;
        return Task.FromResult(true);
    }, cancellationToken);

    private async Task<T> DecideAsync<T>(Guid id, Func<VisitCharge, VisitCharging.Visit, Task<T>> decide, CancellationToken cancellationToken)
    {
        var encounterId = await dbContext.VisitCharges.Where(c => c.Id == id).Select(c => (Guid?)c.EncounterId).SingleOrDefaultAsync(cancellationToken)
            ?? throw new KeyNotFoundException($"Charge '{id}' not found.");
        var visit = (await VisitCharging.GetVisitAsync(dbContext, encounterId, cancellationToken))!;
        await using var transaction = await dbContext.BeginLockedAsync([visit.Key], cancellationToken);
        var result = await decide(await dbContext.VisitCharges.SingleAsync(c => c.Id == id, cancellationToken), visit);
        await dbContext.SaveChangesAsync(cancellationToken);
        if (transaction is not null) await transaction.CommitAsync(cancellationToken);
        return result;
    }
}
