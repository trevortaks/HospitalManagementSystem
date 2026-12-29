using HospitalMS.Business.Models;
using HospitalMS.Data.Persistence;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace HospitalMS.Business.Services;

public sealed class MedicationService(HospitalDbContext dbContext) : IMedicationService
{
    public async Task<IReadOnlyList<MedicationResponse>> GetAllAsync(bool? activeOnly = null, CancellationToken cancellationToken = default)
    {
        var query = dbContext.Medications.AsNoTracking().Include(m => m.InventoryItem).AsQueryable();

        if (activeOnly == true)
            query = query.Where(m => m.IsActive);

        var meds = await query.OrderBy(m => m.GenericName).ToListAsync(cancellationToken);
        return meds.Select(ToResponse).ToArray();
    }

    public async Task<PagedResult<MedicationResponse>> SearchAsync(ListQuery list, CancellationToken cancellationToken = default)
    {
        IQueryable<Medication> query = dbContext.Medications.AsNoTracking().Include(m => m.InventoryItem);
        if (list.Status is ActiveState.Active or ActiveState.Inactive) query = query.Where(x => x.IsActive == (list.Status == ActiveState.Active));
        foreach (var word in Paging.Words(list.Text))
            query = query.Where(x => x.GenericName.ToLower().Contains(word) || x.Form.ToLower().Contains(word)
                || (x.BrandName != null && x.BrandName.ToLower().Contains(word)));

        var sorted = list.Sort switch
        {
            "brand" => query.By(x => x.BrandName, list.Desc),
            "form" => query.By(x => x.Form, list.Desc),
            "status" => query.By(x => !x.IsActive, list.Desc),
            _ => query.By(x => x.GenericName, list.Desc)
        };
        return await sorted.ToPageAsync(list.Page, list.PageSize, ToResponse, cancellationToken);
    }

    public async Task<MedicationResponse?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var med = await dbContext.Medications.AsNoTracking().Include(m => m.InventoryItem)
            .FirstOrDefaultAsync(m => m.Id == id, cancellationToken);
        return med is null ? null : ToResponse(med);
    }

    public async Task<MedicationResponse> CreateAsync(CreateMedicationRequest request, CancellationToken cancellationToken = default)
    {
        var med = new Medication
        {
            GenericName = request.GenericName,
            BrandName = request.BrandName,
            Form = request.Form,
            Strength = request.Strength,
            RouteOfAdministration = request.RouteOfAdministration,
            IsControlled = request.IsControlled,
            IsActive = request.IsActive
        };
        dbContext.Medications.Add(med);
        await dbContext.SaveChangesAsync(cancellationToken);
        return ToResponse(med);
    }

    public async Task<MedicationResponse> UpdateAsync(Guid id, UpdateMedicationRequest request, CancellationToken cancellationToken = default)
    {
        var med = await dbContext.Medications.FindAsync([id], cancellationToken)
            ?? throw new KeyNotFoundException($"Medication '{id}' was not found.");

        med.GenericName = request.GenericName;
        med.BrandName = request.BrandName;
        med.Form = request.Form;
        med.Strength = request.Strength;
        med.RouteOfAdministration = request.RouteOfAdministration;
        med.IsControlled = request.IsControlled;
        med.IsActive = request.IsActive;

        await dbContext.SaveChangesAsync(cancellationToken);
        return await LoadAsync(id, cancellationToken);
    }

    public async Task<MedicationResponse> LinkStockItemAsync(Guid id, LinkStockItemRequest request, CancellationToken cancellationToken = default)
    {
        var med = await dbContext.Medications.FindAsync([id], cancellationToken)
            ?? throw new KeyNotFoundException($"Medication '{id}' was not found.");
        if (request.InventoryItemId is { } itemId && itemId != med.InventoryItemId
            && !await dbContext.InventoryItems.AnyAsync(i => i.Id == itemId && i.IsActive, cancellationToken))
            throw new ArgumentException("Choose an active stock item.");

        med.InventoryItemId = request.InventoryItemId;
        await dbContext.SaveChangesAsync(cancellationToken);
        return await LoadAsync(id, cancellationToken);
    }

    public async Task<MedicationResponse> ToggleActiveAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var med = await dbContext.Medications.FindAsync([id], cancellationToken)
            ?? throw new KeyNotFoundException($"Medication '{id}' was not found.");

        med.IsActive = !med.IsActive;
        await dbContext.SaveChangesAsync(cancellationToken);
        return await LoadAsync(id, cancellationToken);
    }

    private async Task<MedicationResponse> LoadAsync(Guid id, CancellationToken cancellationToken) =>
        await GetByIdAsync(id, cancellationToken) ?? throw new KeyNotFoundException($"Medication '{id}' was not found.");

    private static MedicationResponse ToResponse(Medication m) => new(
        m.Id, m.GenericName, m.BrandName, m.Form, m.Strength,
        m.RouteOfAdministration, m.IsControlled, m.IsActive, m.CreatedAtUtc,
        m.InventoryItemId, m.InventoryItem?.Name, m.InventoryItem?.Unit);
}
