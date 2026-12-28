using HospitalMS.Business.Models;
using HospitalMS.Data.Persistence;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace HospitalMS.Business.Services;

public sealed class ImagingService(HospitalDbContext dbContext) : IImagingService
{
    public async Task<IReadOnlyList<ImagingRequestResponse>> GetAllRequestsAsync(
        Guid? patientId = null, Guid? encounterId = null, string? status = null,
        CancellationToken cancellationToken = default)
    {
        var query = Detailed();

        if (patientId.HasValue)   query = query.Where(r => r.PatientId == patientId.Value);
        if (encounterId.HasValue) query = query.Where(r => r.EncounterId == encounterId.Value);
        if (!string.IsNullOrWhiteSpace(status)) query = query.Where(r => r.Status == status);

        var requests = await query.OrderByDescending(r => r.RequestedAtUtc).ToListAsync(cancellationToken);
        return requests.Select(ToResponse).ToArray();
    }

    private IQueryable<ImagingRequest> Detailed() => dbContext.ImagingRequests.AsNoTracking()
            .Include(r => r.Patient)
            .Include(r => r.RequestedByUser)
            .Include(r => r.ReviewedByUser)
            .Include(r => r.Report).ThenInclude(rep => rep!.RadiologyUser);

    public async Task<PagedResult<ImagingRequestResponse>> SearchAsync(ListQuery list, CancellationToken cancellationToken = default)
    {
        var query = Detailed();
        if (list.PatientId is { } patientId) query = query.Where(x => x.PatientId == patientId);
        if (list.EncounterId is { } encounterId) query = query.Where(x => x.EncounterId == encounterId);
        if (!string.IsNullOrWhiteSpace(list.Status)) query = query.Where(x => x.Status == list.Status);
        foreach (var word in Paging.Words(list.Text))
            query = query.Where(x =>
                x.Patient.FirstName.ToLower().Contains(word) || x.Patient.LastName.ToLower().Contains(word)
                || x.Patient.MedicalRecordNumber.ToLower().Contains(word)
                || x.Modality.ToLower().Contains(word) || (x.BodyPart != null && x.BodyPart.ToLower().Contains(word)));

        var sorted = list.Sort switch
        {
            "patient" => query.By(x => x.Patient.LastName, list.Desc).Then(x => x.Patient.FirstName, list.Desc),
            "modality" => query.By(x => x.Modality, list.Desc),
            "bodypart" => query.By(x => x.BodyPart, list.Desc),
            "doctor" => query.By(x => x.RequestedByUser.LastName, list.Desc).Then(x => x.RequestedByUser.FirstName, list.Desc),
            "priority" => query.By(x => x.Priority, list.Desc),
            "status" => query.By(x => x.Status, list.Desc),
            "date" => query.By(x => x.RequestedAtUtc, list.Desc),
            _ => query.OrderByDescending(x => x.RequestedAtUtc)
        };
        return await sorted.ToPageAsync(list.Page, list.PageSize, ToResponse, cancellationToken);
    }

    public async Task<ImagingRequestResponse?> GetRequestByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var request = await FindRequestAsync(id, cancellationToken);
        return request is null ? null : ToResponse(request);
    }

    public async Task<ImagingRequestResponse> CreateRequestAsync(CreateImagingRequestRequest request, CancellationToken cancellationToken = default)
    {
        var entity = new ImagingRequest
        {
            EncounterId = request.EncounterId,
            PatientId = request.PatientId,
            RequestedByUserId = request.RequestedByUserId,
            Modality = request.Modality,
            BodyPart = request.BodyPart,
            ClinicalIndication = request.ClinicalIndication,
            Priority = request.Priority
        };
        dbContext.ImagingRequests.Add(entity);
        await using var transaction = await dbContext.BeginLockedAsync([], cancellationToken);
        await dbContext.ChargeAsync(ChargeSource.Imaging, entity.Id, entity.Modality, entity.EncounterId,
            entity.Modality, 1, entity.RequestedByUserId, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
        if (transaction is not null) await transaction.CommitAsync(cancellationToken);
        return ToResponse(await LoadRequestAsync(entity.Id, cancellationToken));
    }

    public async Task<ImagingRequestResponse> UpdateStatusAsync(Guid id, string status, CancellationToken cancellationToken = default)
    {
        var request = await dbContext.ImagingRequests.FindAsync([id], cancellationToken)
            ?? throw new KeyNotFoundException($"Imaging request '{id}' not found.");

        if (request.Status == ImagingRequestStatus.Cancelled)
            throw new InvalidOperationException("Cannot update status of a cancelled request.");

        request.Status = status;
        await SaveStatusAsync(request, cancellationToken);
        return ToResponse(await LoadRequestAsync(id, cancellationToken));
    }

    public async Task<ImagingRequestResponse> CancelRequestAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var request = await dbContext.ImagingRequests.FindAsync([id], cancellationToken)
            ?? throw new KeyNotFoundException($"Imaging request '{id}' not found.");

        if (request.Status == ImagingRequestStatus.Reported)
            throw new InvalidOperationException("Cannot cancel a request that has already been reported.");

        request.Status = ImagingRequestStatus.Cancelled;
        await SaveStatusAsync(request, cancellationToken);
        return ToResponse(await LoadRequestAsync(id, cancellationToken));
    }

    private async Task SaveStatusAsync(ImagingRequest request, CancellationToken cancellationToken)
    {
        await using var transaction = await dbContext.BeginLockedAsync([], cancellationToken);
        if (request.Status == ImagingRequestStatus.Cancelled)
            await dbContext.RemoveChargeAsync(ChargeSource.Imaging, request.Id, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
        if (transaction is not null) await transaction.CommitAsync(cancellationToken);
    }

    public async Task<ImagingRequestResponse> CreateReportAsync(Guid requestId, CreateImagingReportRequest request, CancellationToken cancellationToken = default)
    {
        var imagingRequest = await dbContext.ImagingRequests.FindAsync([requestId], cancellationToken)
            ?? throw new KeyNotFoundException($"Imaging request '{requestId}' not found.");

        if (imagingRequest.Status == ImagingRequestStatus.Cancelled)
            throw new InvalidOperationException("Cannot report on a cancelled imaging request.");

        var existingReport = await dbContext.ImagingReports
            .FirstOrDefaultAsync(r => r.RequestId == requestId, cancellationToken);
        if (existingReport is not null)
            throw new InvalidOperationException("A report already exists for this imaging request.");

        var report = new ImagingReport
        {
            RequestId = requestId,
            RadiologyUserId = request.RadiologyUserId,
            ReportText = request.ReportText,
            Impression = request.Impression,
            AttachmentPath = request.AttachmentPath
        };
        dbContext.ImagingReports.Add(report);

        imagingRequest.Status = ImagingRequestStatus.Reported;
        await dbContext.SaveChangesAsync(cancellationToken);

        return ToResponse(await LoadRequestAsync(requestId, cancellationToken));
    }

    private async Task<ImagingRequest?> FindRequestAsync(Guid id, CancellationToken cancellationToken) =>
        await dbContext.ImagingRequests
            .AsNoTracking()
            .Include(r => r.Patient)
            .Include(r => r.RequestedByUser)
            .Include(r => r.ReviewedByUser)
            .Include(r => r.Report).ThenInclude(rep => rep!.RadiologyUser)
            .FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

    /// <summary>One that is known to be there, because it was just saved.</summary>
    private async Task<ImagingRequest> LoadRequestAsync(Guid id, CancellationToken cancellationToken) =>
        await FindRequestAsync(id, cancellationToken) ?? throw new KeyNotFoundException($"Request '{id}' was not found.");

    private static ImagingRequestResponse ToResponse(ImagingRequest r) => new(
        r.Id, r.EncounterId,
        r.PatientId, $"{r.Patient.FirstName} {r.Patient.LastName}", r.Patient.MedicalRecordNumber,
        r.RequestedByUserId, PersonName.Of(r.RequestedByUser),
        r.Modality, r.BodyPart, r.ClinicalIndication, r.Priority, r.Status,
        r.RequestedAtUtc,
        r.Report is null ? null : new ImagingReportResponse(
            r.Report.Id, r.Report.RequestId, r.Report.RadiologyUserId,
            PersonName.Of(r.Report.RadiologyUser),
            r.Report.ReportText, r.Report.Impression,
            r.Report.ReportedAtUtc, r.Report.AttachmentPath),
        r.ReviewedAtUtc, r.ReviewedByUser is null ? null : PersonName.Of(r.ReviewedByUser),
        r.Patient.DateOfBirth);
}
