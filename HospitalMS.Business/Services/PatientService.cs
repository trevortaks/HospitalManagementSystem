using HospitalMS.Business.Models;
using HospitalMS.Business.Repositories;
using HospitalMS.Data.Persistence;
using HospitalMS.Data.Persistence.Entities;

namespace HospitalMS.Business.Services;

public sealed class PatientService(IRepository<Patient> repository, HospitalDbContext dbContext) : IPatientService
{
    public async Task<IReadOnlyList<PatientResponse>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var patients = await repository.GetAllAsync(cancellationToken);
        return patients.Select(ToResponse).ToArray();
    }

    public async Task<PagedResult<PatientResponse>> GetPageAsync(ListQuery list, CancellationToken cancellationToken = default)
    {
        var page = await repository.PageAsync(query =>
        {
            foreach (var word in Paging.Words(list.Text))
                query = query.Where(p =>
                    p.FirstName.ToLower().Contains(word) ||
                    p.LastName.ToLower().Contains(word) ||
                    p.MedicalRecordNumber.ToLower().Contains(word) ||
                    p.Email.ToLower().Contains(word) ||
                    (p.PhoneNumber != null && p.PhoneNumber.Contains(word)));

            return list.Sort switch
            {
                "born" => query.By(p => p.DateOfBirth, list.Desc),
                "email" => query.By(p => p.Email, list.Desc),
                "mrn" => query.By(p => p.MedicalRecordNumber, list.Desc),
                "registered" => query.By(p => p.CreatedAtUtc, list.Desc),
                _ => query.By(p => p.LastName, list.Desc).Then(p => p.FirstName, list.Desc)
            };
        }, list.Page, list.PageSize, cancellationToken);

        return new PagedResult<PatientResponse>([.. page.Items.Select(ToResponse)], page.Total, page.Page, page.PageSize);
    }

    private const int MaxSearchResults = 20;

    public async Task<IReadOnlyList<PatientSearchResult>> SearchAsync(string? term, CancellationToken cancellationToken = default)
    {
        var words = (term ?? string.Empty).ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0) return [];

        var patients = await repository.ListAsync(query =>
        {
            foreach (var word in words)
                query = query.Where(p =>
                    p.FirstName.ToLower().Contains(word) ||
                    p.LastName.ToLower().Contains(word) ||
                    p.MedicalRecordNumber.ToLower().Contains(word) ||
                    (p.PhoneNumber != null && p.PhoneNumber.Contains(word)));

            return query.OrderBy(p => p.LastName).ThenBy(p => p.FirstName).ThenBy(p => p.Id).Take(MaxSearchResults);
        }, cancellationToken);

        return patients
            .Select(p => new PatientSearchResult(p.Id, $"{p.FirstName} {p.LastName}", p.MedicalRecordNumber, p.DateOfBirth))
            .ToArray();
    }

    public async Task<PatientResponse?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var patient = await repository.GetByIdAsync(id, cancellationToken);
        return patient is null ? null : ToResponse(patient);
    }

    public async Task<PatientResponse> CreateAsync(CreatePatientRequest request, CancellationToken cancellationToken = default)
    {
        var patient = new Patient
        {
            MedicalRecordNumber = string.IsNullOrWhiteSpace(request.MedicalRecordNumber)
                ? await dbContext.NextPatientNumberAsync(cancellationToken)
                : request.MedicalRecordNumber.Trim(),
            FirstName = request.FirstName,
            LastName = request.LastName,
            DateOfBirth = request.DateOfBirth,
            Email = request.Email,
            PhoneNumber = request.PhoneNumber,
            Gender = request.Gender,
            BloodGroup = request.BloodGroup,
            AddressLine1 = request.AddressLine1,
            AddressLine2 = request.AddressLine2,
            City = request.City,
            State = request.State,
            PostalCode = request.PostalCode,
            Country = request.Country,
            EmergencyContactName = request.EmergencyContactName,
            EmergencyContactPhone = request.EmergencyContactPhone,
            EmergencyContactRelationship = request.EmergencyContactRelationship,
            EmergencyContactEmail = request.EmergencyContactEmail,
            Allergies = request.Allergies,
            ChronicConditions = request.ChronicConditions,
            Notes = request.Notes,
            NoEmails = request.EmailsAllowed == false,
            NoSms = request.SmsAllowed == false
        };
        await repository.AddAsync(patient, cancellationToken);
        return ToResponse(patient);
    }

    public async Task<PatientResponse> UpdateAsync(Guid id, UpdatePatientRequest request, CancellationToken cancellationToken = default)
    {
        var patient = await repository.GetByIdAsync(id, cancellationToken)
            ?? throw new KeyNotFoundException($"Patient '{id}' was not found.");

        patient.FirstName = request.FirstName;
        patient.LastName = request.LastName;
        patient.DateOfBirth = request.DateOfBirth;
        patient.Email = request.Email;
        patient.PhoneNumber = request.PhoneNumber;
        patient.Gender = request.Gender;
        patient.BloodGroup = request.BloodGroup;
        patient.AddressLine1 = request.AddressLine1;
        patient.AddressLine2 = request.AddressLine2;
        patient.City = request.City;
        patient.State = request.State;
        patient.PostalCode = request.PostalCode;
        patient.Country = request.Country;
        patient.EmergencyContactName = request.EmergencyContactName;
        patient.EmergencyContactPhone = request.EmergencyContactPhone;
        patient.EmergencyContactRelationship = request.EmergencyContactRelationship;
        patient.EmergencyContactEmail = request.EmergencyContactEmail;
        patient.Allergies = request.Allergies;
        patient.ChronicConditions = request.ChronicConditions;
        patient.Notes = request.Notes;
        if (request.EmailsAllowed is { } emails) patient.NoEmails = !emails;
        if (request.SmsAllowed is { } sms) patient.NoSms = !sms;
        patient.UpdatedAtUtc = DateTime.UtcNow;

        await repository.UpdateAsync(patient, cancellationToken);
        return ToResponse(patient);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var patient = await repository.GetByIdAsync(id, cancellationToken)
            ?? throw new KeyNotFoundException($"Patient '{id}' was not found.");
        await repository.DeleteAsync(patient, cancellationToken);
    }

    private static PatientResponse ToResponse(Patient p) => new(
        p.Id,
        p.MedicalRecordNumber,
        p.FirstName,
        p.LastName,
        p.DateOfBirth,
        p.Email,
        p.PhoneNumber,
        p.Gender,
        p.BloodGroup,
        p.AddressLine1,
        p.AddressLine2,
        p.City,
        p.State,
        p.PostalCode,
        p.Country,
        p.EmergencyContactName,
        p.EmergencyContactPhone,
        p.EmergencyContactRelationship,
        p.EmergencyContactEmail,
        p.Allergies,
        p.ChronicConditions,
        p.Notes,
        p.CreatedAtUtc,
        p.UpdatedAtUtc,
        !p.NoEmails,
        !p.NoSms);
}
