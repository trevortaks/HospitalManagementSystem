using HospitalMS.Business.Models;

namespace HospitalMS.Business.Services;

/// <summary>
/// Connects a patient's sign-in to their medical record. The patient says who they are, and a member of
/// staff who has checked their identity decides. Nothing links by itself, however well the details match.
/// Broken rules throw <see cref="ArgumentException"/> (bad input) or <see cref="InvalidOperationException"/> (conflict).
/// </summary>
public interface IPatientLinkService
{
    /// <summary>The user's latest request, or null.</summary>
    Task<MyPatientLinkResponse?> GetMineAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<MyPatientLinkResponse> SubmitAsync(Guid userId, SubmitPatientLinkRequest request, CancellationToken cancellationToken = default);
    /// <summary>Withdraws the user's waiting request; false when there is none.</summary>
    Task<bool> WithdrawAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Waiting requests, oldest first, each with the records it may belong to.</summary>
    Task<IReadOnlyList<PatientLinkReviewResponse>> GetPendingAsync(CancellationToken cancellationToken = default);
    /// <summary>The latest decided requests, newest first.</summary>
    Task<IReadOnlyList<PatientLinkReviewResponse>> GetRecentlyReviewedAsync(CancellationToken cancellationToken = default);
    Task ApproveAsync(Guid id, Guid reviewerId, ApprovePatientLinkRequest request, CancellationToken cancellationToken = default);
    Task RejectAsync(Guid id, Guid reviewerId, string reason, CancellationToken cancellationToken = default);
    /// <summary>Undoes an approval, for example because the wrong record was chosen.</summary>
    Task RevokeAsync(Guid id, Guid reviewerId, string reason, CancellationToken cancellationToken = default);
}
