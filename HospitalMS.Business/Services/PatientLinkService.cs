using HospitalMS.Business.Models;
using HospitalMS.Common.Constants;
using HospitalMS.Data.Persistence;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace HospitalMS.Business.Services;

public sealed class PatientLinkService(HospitalDbContext dbContext, AccountOptions? accounts = null) : IPatientLinkService
{
    private const int MaxNameLength = 100;
    private const int MaxPhoneLength = 20;
    private const int MaxMrnLength = 32;
    private const int MaxNotesLength = 500;
    private const int MaxAgeYears = 130;
    private const int RecentlyReviewed = 50;

    public async Task<MyPatientLinkResponse?> GetMineAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var request = await dbContext.PatientLinkRequests
            .AsNoTracking()
            .Where(r => r.UserId == userId)
            .OrderByDescending(r => r.RequestedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);

        return request is null ? null : ToMine(request);
    }

    public async Task<MyPatientLinkResponse> SubmitAsync(
        Guid userId, SubmitPatientLinkRequest request, CancellationToken cancellationToken = default)
    {
        var user = await dbContext.Users.AsNoTracking()
            .SingleOrDefaultAsync(u => u.Id == userId && u.IsActive && u.Role == UserRoles.Patient, cancellationToken)
            ?? throw new InvalidOperationException("Only patient accounts can be linked to a patient record.");
        if (user.LinkedPatientId is not null)
            throw new InvalidOperationException("Your account is already linked to your patient record.");
        if (accounts?.Verification == EmailVerification.Required && user.EmailVerifiedAtUtc is null)
            throw new InvalidOperationException("Confirm your email address first: open the link we sent you, or ask for a new one under My account.");
        if (await dbContext.PatientLinkRequests.AnyAsync(
                r => r.UserId == userId && r.Status == PatientLinkStatus.Pending, cancellationToken))
            throw new InvalidOperationException("Your request is already waiting for the hospital to check it.");

        var today = DateTime.UtcNow.Date;
        if (request.DateOfBirth.Date > today || request.DateOfBirth.Date < today.AddYears(-MaxAgeYears))
            throw new ArgumentException("Enter your date of birth.");

        var mrn = request.MedicalRecordNumber?.Trim();
        if (mrn?.Length > MaxMrnLength)
            throw new ArgumentException($"The medical record number can be at most {MaxMrnLength} characters long.");

        var link = new PatientLinkRequest
        {
            UserId = userId,
            FirstName = Required(request.FirstName, "first name", MaxNameLength),
            LastName = Required(request.LastName, "last name", MaxNameLength),
            DateOfBirth = request.DateOfBirth.Date,
            PhoneNumber = Required(request.PhoneNumber, "phone number", MaxPhoneLength),
            MedicalRecordNumber = string.IsNullOrEmpty(mrn) ? null : mrn
        };
        dbContext.PatientLinkRequests.Add(link);
        await dbContext.NotifyRoleAsync(NotificationKind.LinkRequested, $"{NotificationKind.LinkRequested}:{link.Id:N}", UserRoles.Receptionist, userId, DateTime.UtcNow, cancellationToken, link.Id);
        await SaveAsync("Your request is already waiting for the hospital to check it.", cancellationToken);
        return ToMine(link);
    }

    public async Task<bool> WithdrawAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var request = await dbContext.PatientLinkRequests
            .SingleOrDefaultAsync(r => r.UserId == userId && r.Status == PatientLinkStatus.Pending, cancellationToken);
        if (request is null) return false;

        request.Status = PatientLinkStatus.Withdrawn;
        await dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<IReadOnlyList<PatientLinkReviewResponse>> GetPendingAsync(CancellationToken cancellationToken = default)
    {
        var requests = await ReviewQuery()
            .Where(r => r.Status == PatientLinkStatus.Pending)
            .OrderBy(r => r.RequestedAtUtc)
            .ToListAsync(cancellationToken);

        var responses = new List<PatientLinkReviewResponse>(requests.Count);
        foreach (var request in requests)
            responses.Add(ToReview(request, await FindMatchesAsync(request, cancellationToken)));
        return responses;
    }

    public async Task<IReadOnlyList<PatientLinkReviewResponse>> GetRecentlyReviewedAsync(CancellationToken cancellationToken = default)
    {
        var requests = await ReviewQuery()
            .Where(r => r.ReviewedAtUtc != null)
            .OrderByDescending(r => r.ReviewedAtUtc)
            .Take(RecentlyReviewed)
            .ToListAsync(cancellationToken);

        return requests.Select(r => ToReview(r, [])).ToArray();
    }

    public async Task ApproveAsync(
        Guid id, Guid reviewerId, ApprovePatientLinkRequest request, CancellationToken cancellationToken = default)
    {
        if (!request.IdentityChecked)
            throw new ArgumentException("Check the person's identity first, and confirm that you did.");

        var newMrn = request.NewMedicalRecordNumber?.Trim();
        if (request.PatientId is null == string.IsNullOrEmpty(newMrn))
            throw new ArgumentException("Choose an existing patient record, or enter a medical record number for a new one.");

        var link = await GetAsync(id, PatientLinkStatus.Pending, cancellationToken);
        if (link.User.LinkedPatientId is not null)
            throw new InvalidOperationException("This account is already linked to a patient record.");

        var patientId = request.PatientId is { } existing
            ? await CheckExistingRecordAsync(existing, cancellationToken)
            : await AddRecordAsync(link, newMrn!, cancellationToken);

        link.User.LinkedPatientId = patientId;
        link.PatientId = patientId;
        Decide(link, PatientLinkStatus.Approved, reviewerId, null);
        await dbContext.TellAboutLinkAsync(link, NotificationKind.LinkApproved, DateTime.UtcNow, cancellationToken);

        // One save, so the new record, the link and the decision are stored together or not at all.
        await SaveAsync("That patient record was just linked or created by someone else. Reload the page and try again.", cancellationToken);
    }

    public async Task RejectAsync(Guid id, Guid reviewerId, string reason, CancellationToken cancellationToken = default)
    {
        reason = Required(reason, "reason", MaxNotesLength);
        var link = await GetAsync(id, PatientLinkStatus.Pending, cancellationToken);
        Decide(link, PatientLinkStatus.Rejected, reviewerId, reason);
        await dbContext.TellAboutLinkAsync(link, NotificationKind.LinkRefused, DateTime.UtcNow, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task RevokeAsync(Guid id, Guid reviewerId, string reason, CancellationToken cancellationToken = default)
    {
        reason = Required(reason, "reason", MaxNotesLength);
        var link = await GetAsync(id, PatientLinkStatus.Approved, cancellationToken);

        // The account may have been linked again since; that later link has its own request.
        if (link.User.LinkedPatientId == link.PatientId)
            link.User.LinkedPatientId = null;
        Decide(link, PatientLinkStatus.Revoked, reviewerId, reason);
        await dbContext.TellAboutLinkAsync(link, NotificationKind.LinkRemoved, DateTime.UtcNow, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private async Task<PatientLinkRequest> GetAsync(Guid id, string status, CancellationToken cancellationToken)
    {
        var link = await dbContext.PatientLinkRequests
            .Include(r => r.User)
            .SingleOrDefaultAsync(r => r.Id == id, cancellationToken)
            ?? throw new KeyNotFoundException($"Patient link request '{id}' was not found.");

        return link.Status == status
            ? link
            : throw new InvalidOperationException($"This request is already {link.Status.ToLowerInvariant()}. Reload the page.");
    }

    private async Task<Guid> CheckExistingRecordAsync(Guid patientId, CancellationToken cancellationToken)
    {
        if (!await dbContext.Patients.AnyAsync(p => p.Id == patientId, cancellationToken))
            throw new ArgumentException("Choose a patient from the list.");
        if (await dbContext.Users.AnyAsync(u => u.LinkedPatientId == patientId, cancellationToken))
            throw new InvalidOperationException("That patient record already has an account.");
        return patientId;
    }

    private async Task<Guid> AddRecordAsync(PatientLinkRequest link, string mrn, CancellationToken cancellationToken)
    {
        if (mrn.Length > MaxMrnLength)
            throw new ArgumentException($"The medical record number can be at most {MaxMrnLength} characters long.");
        if (await dbContext.Patients.AnyAsync(p => p.MedicalRecordNumber == mrn, cancellationToken))
            throw new InvalidOperationException($"Medical record number '{mrn}' already belongs to a patient.");

        var patient = new Patient
        {
            MedicalRecordNumber = mrn,
            FirstName = link.FirstName,
            LastName = link.LastName,
            DateOfBirth = link.DateOfBirth,
            PhoneNumber = link.PhoneNumber,
            Email = link.User.Email
        };
        dbContext.Patients.Add(patient);
        return patient.Id;
    }

    /// <summary>Records with the same number, or with the same last name and date of birth.</summary>
    private async Task<IReadOnlyList<PatientLinkMatch>> FindMatchesAsync(PatientLinkRequest request, CancellationToken cancellationToken)
    {
        var mrn = request.MedicalRecordNumber?.ToLower();
        var firstName = request.FirstName.ToLower();
        var lastName = request.LastName.ToLower();
        var nextDay = request.DateOfBirth.AddDays(1);

        var patients = await dbContext.Patients
            .AsNoTracking()
            .Where(p => (mrn != null && p.MedicalRecordNumber.ToLower() == mrn)
                     || (p.LastName.ToLower() == lastName && p.DateOfBirth >= request.DateOfBirth && p.DateOfBirth < nextDay))
            .OrderBy(p => p.LastName).ThenBy(p => p.FirstName)
            .Take(10)
            .Select(p => new { Patient = p, HasAccount = dbContext.Users.Any(u => u.LinkedPatientId == p.Id) })
            .ToListAsync(cancellationToken);

        return patients
            .Select(x => new PatientLinkMatch(
                x.Patient.Id,
                $"{x.Patient.FirstName} {x.Patient.LastName}",
                x.Patient.MedicalRecordNumber,
                x.Patient.DateOfBirth,
                x.Patient.PhoneNumber,
                SameMedicalRecordNumber: x.Patient.MedicalRecordNumber.ToLower() == mrn,
                SameName: x.Patient.FirstName.ToLower() == firstName && x.Patient.LastName.ToLower() == lastName,
                SameDateOfBirth: x.Patient.DateOfBirth.Date == request.DateOfBirth.Date,
                x.HasAccount))
            .OrderByDescending(m => (m.SameMedicalRecordNumber ? 1 : 0) + (m.SameName ? 1 : 0) + (m.SameDateOfBirth ? 1 : 0))
            .ToArray();
    }

    /// <summary>Unique indexes catch what two requests at the same moment both failed to see.</summary>
    private async Task SaveAsync(string conflictMessage, CancellationToken cancellationToken)
    {
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex is not DbUpdateConcurrencyException
            && ex.InnerException is System.Data.Common.DbException { SqlState: UniqueViolation })
        {
            throw new InvalidOperationException(conflictMessage, ex);
        }
    }

    private const string UniqueViolation = "23505"; // PostgreSQL error code

    private IQueryable<PatientLinkRequest> ReviewQuery() => dbContext.PatientLinkRequests
        .AsNoTracking()
        .Include(r => r.User)
        .Include(r => r.Patient)
        .Include(r => r.ReviewedByUser);

    private static void Decide(PatientLinkRequest link, string status, Guid reviewerId, string? notes)
    {
        link.Status = status;
        link.ReviewedByUserId = reviewerId;
        link.ReviewedAtUtc = DateTime.UtcNow;
        link.ReviewNotes = notes;
    }

    private static string Required(string? value, string name, int maxLength)
    {
        value = value?.Trim();
        if (string.IsNullOrEmpty(value)) throw new ArgumentException($"Enter a {name}.");
        if (value.Length > maxLength) throw new ArgumentException($"The {name} can be at most {maxLength} characters long.");
        return value;
    }

    private static MyPatientLinkResponse ToMine(PatientLinkRequest r) => new(
        r.Status, r.FirstName, r.LastName, r.DateOfBirth, r.PhoneNumber, r.MedicalRecordNumber, r.RequestedAtUtc, r.ReviewNotes);

    private static PatientLinkReviewResponse ToReview(PatientLinkRequest r, IReadOnlyList<PatientLinkMatch> matches) => new(
        r.Id, r.User.Username, r.User.Email,
        r.FirstName, r.LastName, r.DateOfBirth, r.PhoneNumber, r.MedicalRecordNumber,
        r.Status, r.RequestedAtUtc,
        r.Patient is null ? null : $"{r.Patient.FirstName} {r.Patient.LastName}", r.Patient?.MedicalRecordNumber,
        r.ReviewedByUser?.Username, r.ReviewedAtUtc, r.ReviewNotes, matches);
}
