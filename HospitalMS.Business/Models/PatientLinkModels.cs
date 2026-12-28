namespace HospitalMS.Business.Models;

/// <summary>Who a signed-up patient says they are.</summary>
public sealed record SubmitPatientLinkRequest(
    string FirstName,
    string LastName,
    DateTime DateOfBirth,
    string PhoneNumber,
    string? MedicalRecordNumber = null);

/// <summary>What the patient sees about their own request. It never says whether a record was found.</summary>
public sealed record MyPatientLinkResponse(
    string Status,
    string FirstName,
    string LastName,
    DateTime DateOfBirth,
    string PhoneNumber,
    string? MedicalRecordNumber,
    DateTime RequestedAtUtc,
    string? ReviewNotes);

/// <summary>An existing record that may be the person who asked.</summary>
public sealed record PatientLinkMatch(
    Guid PatientId,
    string Name,
    string MedicalRecordNumber,
    DateTime DateOfBirth,
    string? PhoneNumber,
    bool SameMedicalRecordNumber,
    bool SameName,
    bool SameDateOfBirth,
    bool HasAccount);

public sealed record PatientLinkReviewResponse(
    Guid Id,
    string Username,
    string Email,
    string FirstName,
    string LastName,
    DateTime DateOfBirth,
    string PhoneNumber,
    string? MedicalRecordNumber,
    string Status,
    DateTime RequestedAtUtc,
    string? PatientName,
    string? PatientMrn,
    string? ReviewedBy,
    DateTime? ReviewedAtUtc,
    string? ReviewNotes,
    IReadOnlyList<PatientLinkMatch> Matches);

/// <summary>Links to <paramref name="PatientId"/>, or to a new record when a new number is given instead.</summary>
public sealed record ApprovePatientLinkRequest(
    Guid? PatientId,
    string? NewMedicalRecordNumber,
    bool IdentityChecked);

/// <summary>A reason the patient will see, for declining a request or removing a link.</summary>
public sealed record PatientLinkReasonRequest(string Reason);
