namespace HospitalMS.Business.Models;

/// <param name="Tariffs">What it pays by, the latest first.</param>
/// <param name="Plans">The plans of all its tariffs.</param>
public sealed record InsuranceProviderResponse(
    Guid Id,
    string Name,
    string? ContactPhone,
    string? ContactEmail,
    string? Address,
    bool IsActive,
    DateTime CreatedAtUtc,
    IReadOnlyList<ProviderTariffResponse>? Tariffs = null,
    IReadOnlyList<string>? Plans = null);

public sealed record ProviderTariffResponse(Guid Id, string Name, DateOnly EffectiveFrom);

public sealed record CreateInsuranceProviderRequest(
    string Name,
    string? ContactPhone = null,
    string? ContactEmail = null,
    string? Address = null);

public sealed record PatientInsuranceResponse(
    Guid Id,
    Guid PatientId,
    Guid ProviderId,
    string ProviderName,
    string PolicyNumber,
    string? GroupNumber,
    bool IsPrimary,
    DateTime? ExpiresAt,
    bool IsActive,
    DateTime CreatedAtUtc,
    string? Plan = null,
    IReadOnlyList<string>? Plans = null);

public sealed record AddPatientInsuranceRequest(
    Guid PatientId,
    Guid ProviderId,
    string PolicyNumber,
    string? GroupNumber = null,
    bool IsPrimary = false,
    DateTime? ExpiresAt = null,
    string? Plan = null);

public sealed record InsuranceClaimResponse(
    Guid Id,
    Guid InvoiceId,
    string InvoiceNumber,
    Guid PatientInsuranceId,
    string ProviderName,
    string PolicyNumber,
    string ClaimNumber,
    string Status,
    decimal? ApprovedAmount,
    string? RejectionReason,
    DateTime SubmittedAtUtc,
    DateTime? ResolvedAtUtc);

public sealed record CreateInsuranceClaimRequest(
    Guid InvoiceId,
    Guid PatientInsuranceId,
    string ClaimNumber);

public sealed record UpdateClaimStatusRequest(
    string Status,
    decimal? ApprovedAmount = null,
    string? RejectionReason = null);
