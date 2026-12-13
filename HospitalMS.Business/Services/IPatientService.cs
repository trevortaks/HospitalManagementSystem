using HospitalMS.Business.Models;

namespace HospitalMS.Business.Services;

public interface IPatientService
{
    /// <summary>Active patients only: archived ones are left out of lists and pickers.</summary>
    Task<IReadOnlyList<PatientResponse>> GetAllAsync(CancellationToken cancellationToken = default);

    /// <summary>Active patients, or with <paramref name="archived"/> only the archived ones.</summary>
    Task<IReadOnlyList<PatientResponse>> GetAllAsync(bool archived, CancellationToken cancellationToken = default);
    /// <summary>One page of active (or archived) patients, by name, optionally filtered by a search.</summary>
    Task<PagedResult<PatientResponse>> GetPageAsync(bool archived, string? search, PageRequest page, CancellationToken cancellationToken = default);

    Task<PatientResponse?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<PatientResponse> CreateAsync(CreatePatientRequest request, CancellationToken cancellationToken = default);
    Task<PatientResponse> UpdateAsync(Guid id, UpdatePatientRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Hides a patient from lists without deleting anything: medical records must be kept.
    /// There is deliberately no hard delete.
    /// </summary>
    Task<PatientResponse> ArchiveAsync(Guid id, Guid? archivedByUserId, CancellationToken cancellationToken = default);
    Task<PatientResponse> RestoreAsync(Guid id, CancellationToken cancellationToken = default);
}
