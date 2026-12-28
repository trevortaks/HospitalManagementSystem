using HospitalMS.Business.Models;

namespace HospitalMS.Business.Services;

public interface IMedicationService
{
    Task<PagedResult<MedicationResponse>> SearchAsync(ListQuery list, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<MedicationResponse>> GetAllAsync(bool? activeOnly = null, CancellationToken cancellationToken = default);
    Task<MedicationResponse?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<MedicationResponse> CreateAsync(CreateMedicationRequest request, CancellationToken cancellationToken = default);
    Task<MedicationResponse> UpdateAsync(Guid id, UpdateMedicationRequest request, CancellationToken cancellationToken = default);
    /// <summary>Chooses the stock that dispensing this medication is taken from.</summary>
    Task<MedicationResponse> LinkStockItemAsync(Guid id, LinkStockItemRequest request, CancellationToken cancellationToken = default);
    Task<MedicationResponse> ToggleActiveAsync(Guid id, CancellationToken cancellationToken = default);
}
