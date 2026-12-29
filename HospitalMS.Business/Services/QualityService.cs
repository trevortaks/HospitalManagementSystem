using HospitalMS.Business.Models;
using HospitalMS.Data.Persistence;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace HospitalMS.Business.Services;

public sealed class QualityService(HospitalDbContext dbContext) : IQualityService
{
    public async Task<QualityIncidentResponse> CreateIncidentAsync(
        CreateQualityIncidentRequest request, CancellationToken ct = default)
    {
        var incident = new QualityIncident
        {
            Title        = request.Title,
            Description  = request.Description,
            IncidentType = request.IncidentType,
            Severity     = request.Severity,
            Status       = QualityIncidentStatus.Open,
            ReportedByUserId = request.ReportedByUserId,
            PatientId    = request.PatientId,
            Location     = request.Location,
            OccurredAtUtc  = request.OccurredAtUtc?.ToUniversalTime() ?? DateTime.UtcNow,
            ReportedAtUtc  = DateTime.UtcNow
        };

        dbContext.QualityIncidents.Add(incident);
        await dbContext.SaveChangesAsync(ct);
        return await GetIncidentByIdAsync(incident.Id, ct);
    }

    public async Task<IReadOnlyList<QualityIncidentResponse>> GetIncidentsAsync(
        string? status = null, string? severity = null, CancellationToken ct = default)
    {
        var query = dbContext.QualityIncidents
            .Include(q => q.ReportedByUser)
            .Include(q => q.AssignedToUser)
            .Include(q => q.Patient)
            .AsNoTracking()
            .AsQueryable();

        if (!string.IsNullOrEmpty(status))
            query = query.Where(q => q.Status == status);
        if (!string.IsNullOrEmpty(severity))
            query = query.Where(q => q.Severity == severity);

        var list = await query.OrderByDescending(q => q.OccurredAtUtc).ToListAsync(ct);
        return list.Select(ToResponse).ToArray();
    }

    public async Task<PagedResult<QualityIncidentResponse>> SearchIncidentsAsync(ListQuery list, string? severity = null, CancellationToken ct = default)
    {
        IQueryable<QualityIncident> query = dbContext.QualityIncidents.AsNoTracking()
            .Include(q => q.ReportedByUser).Include(q => q.AssignedToUser).Include(q => q.Patient);
        if (!string.IsNullOrEmpty(list.Status)) query = query.Where(x => x.Status == list.Status);
        if (!string.IsNullOrEmpty(severity)) query = query.Where(x => x.Severity == severity);
        foreach (var word in Paging.Words(list.Text))
            query = query.Where(x => x.Title.ToLower().Contains(word) || x.IncidentType.ToLower().Contains(word) || (x.Location != null && x.Location.ToLower().Contains(word)));

        var sorted = list.Sort switch
        {
            "title" => query.By(x => x.Title, list.Desc),
            "type" => query.By(x => x.IncidentType, list.Desc),
            "status" => query.By(x => x.Status, list.Desc),
            "occurred" => query.By(x => x.OccurredAtUtc, list.Desc),
            _ => query.OrderByDescending(x => x.OccurredAtUtc)
        };
        return await sorted.ToPageAsync(list.Page, list.PageSize, ToResponse, ct);
    }

    public async Task<QualityIncidentResponse> GetIncidentByIdAsync(Guid id, CancellationToken ct = default)
    {
        var incident = await dbContext.QualityIncidents
            .Include(q => q.ReportedByUser)
            .Include(q => q.AssignedToUser)
            .Include(q => q.Patient)
            .AsNoTracking()
            .FirstOrDefaultAsync(q => q.Id == id, ct)
            ?? throw new KeyNotFoundException($"Incident {id} not found.");
        return ToResponse(incident);
    }

    public async Task<QualityIncidentResponse> AssignIncidentAsync(
        Guid id, AssignQualityIncidentRequest request, CancellationToken ct = default)
    {
        var incident = await dbContext.QualityIncidents.FindAsync([id], ct)
            ?? throw new KeyNotFoundException($"Incident {id} not found.");

        incident.AssignedToUserId = request.AssignedToUserId;
        if (incident.Status == QualityIncidentStatus.Open)
            incident.Status = QualityIncidentStatus.UnderInvestigation;

        await dbContext.SaveChangesAsync(ct);
        return await GetIncidentByIdAsync(id, ct);
    }

    public async Task<QualityIncidentResponse> StartInvestigationAsync(
        Guid id, InvestigateQualityIncidentRequest request, CancellationToken ct = default)
    {
        var incident = await dbContext.QualityIncidents.FindAsync([id], ct)
            ?? throw new KeyNotFoundException($"Incident {id} not found.");

        incident.Status          = QualityIncidentStatus.UnderInvestigation;
        incident.RootCause       = request.RootCause;
        incident.CorrectiveAction = request.CorrectiveAction;

        await dbContext.SaveChangesAsync(ct);
        return await GetIncidentByIdAsync(id, ct);
    }

    public async Task<QualityIncidentResponse> ResolveIncidentAsync(
        Guid id, ResolveQualityIncidentRequest request, CancellationToken ct = default)
    {
        var incident = await dbContext.QualityIncidents.FindAsync([id], ct)
            ?? throw new KeyNotFoundException($"Incident {id} not found.");

        if (incident.Status == QualityIncidentStatus.Resolved
         || incident.Status == QualityIncidentStatus.Closed)
            throw new InvalidOperationException($"Incident is already {incident.Status}.");

        incident.Status        = QualityIncidentStatus.Resolved;
        incident.ResolvedAtUtc = DateTime.UtcNow;
        if (!string.IsNullOrEmpty(request.ResolutionNotes))
            incident.CorrectiveAction = request.ResolutionNotes;

        await dbContext.SaveChangesAsync(ct);
        return await GetIncidentByIdAsync(id, ct);
    }

    public async Task<QualityIncidentResponse> CloseIncidentAsync(Guid id, CancellationToken ct = default)
    {
        var incident = await dbContext.QualityIncidents.FindAsync([id], ct)
            ?? throw new KeyNotFoundException($"Incident {id} not found.");

        if (incident.Status == QualityIncidentStatus.Closed)
            throw new InvalidOperationException("Incident is already Closed.");

        incident.Status = QualityIncidentStatus.Closed;
        incident.ResolvedAtUtc ??= DateTime.UtcNow;

        await dbContext.SaveChangesAsync(ct);
        return await GetIncidentByIdAsync(id, ct);
    }

    public async Task<PatientFeedbackResponse> SubmitFeedbackAsync(
        CreatePatientFeedbackRequest request, CancellationToken ct = default)
    {
        if (request.OverallRating is < 1 or > 5)
            throw new ArgumentException("OverallRating must be between 1 and 5.");

        var feedback = new PatientFeedback
        {
            PatientId      = request.PatientId,
            AppointmentId  = request.AppointmentId,
            OverallRating  = request.OverallRating,
            StaffRating    = request.StaffRating,
            FacilityRating = request.FacilityRating,
            Comments       = request.Comments,
            SubmittedAtUtc = DateTime.UtcNow
        };

        dbContext.PatientFeedback.Add(feedback);
        await dbContext.SaveChangesAsync(ct);

        var patient = await dbContext.Patients.FindAsync([request.PatientId], ct);
        return ToFeedbackResponse(feedback, patient);
    }

    public async Task<IReadOnlyList<PatientFeedbackResponse>> GetFeedbackAsync(
        Guid? patientId = null, CancellationToken ct = default)
    {
        var query = dbContext.PatientFeedback
            .Include(f => f.Patient)
            .AsNoTracking()
            .AsQueryable();

        if (patientId.HasValue)
            query = query.Where(f => f.PatientId == patientId.Value);

        var list = await query.OrderByDescending(f => f.SubmittedAtUtc).ToListAsync(ct);
        return list.Select(f => ToFeedbackResponse(f, f.Patient)).ToArray();
    }

    public async Task<PagedResult<PatientFeedbackResponse>> SearchFeedbackAsync(ListQuery list, CancellationToken ct = default)
    {
        IQueryable<PatientFeedback> query = dbContext.PatientFeedback.AsNoTracking().Include(f => f.Patient);
        if (list.PatientId is { } patientId) query = query.Where(x => x.PatientId == patientId);
        foreach (var word in Paging.Words(list.Text))
            query = query.Where(x => x.Patient.FirstName.ToLower().Contains(word) || x.Patient.LastName.ToLower().Contains(word)
                || (x.Comments != null && x.Comments.ToLower().Contains(word)));

        var sorted = list.Sort switch
        {
            "patient" => query.By(x => x.Patient.LastName, list.Desc).Then(x => x.Patient.FirstName, list.Desc),
            "overall" => query.By(x => x.OverallRating, list.Desc),
            "submitted" => query.By(x => x.SubmittedAtUtc, list.Desc),
            _ => query.OrderByDescending(x => x.SubmittedAtUtc)
        };
        return await sorted.ToPageAsync(list.Page, list.PageSize, f => ToFeedbackResponse(f, f.Patient), ct);
    }

    public async Task<QualitySummary> GetSummaryAsync(CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var monthStart = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc);

        var incidents = await dbContext.QualityIncidents
            .GroupBy(i => new { i.IncidentType, i.Severity, i.Status })
            .Select(g => new { g.Key.IncidentType, g.Key.Severity, g.Key.Status, Count = g.Count(), ThisMonth = g.Count(i => i.ResolvedAtUtc >= monthStart) })
            .ToListAsync(ct);
        var ratings = await dbContext.PatientFeedback.GroupBy(f => f.OverallRating).Select(g => new { Rating = g.Key, Count = g.Count() }).ToListAsync(ct);

        var responses = ratings.Sum(r => r.Count);
        var average = responses > 0 ? (double)ratings.Sum(r => r.Rating * r.Count) / responses : 0.0;
        return new QualitySummary(
            incidents.Where(i => i.Status == QualityIncidentStatus.Open).Sum(i => i.Count),
            incidents.Where(i => i.Status == QualityIncidentStatus.UnderInvestigation).Sum(i => i.Count),
            incidents.Where(i => i.Status is QualityIncidentStatus.Resolved or QualityIncidentStatus.Closed).Sum(i => i.ThisMonth),
            responses, Math.Round(average, 1),
            [.. incidents.GroupBy(i => i.IncidentType).Select(g => new LabelCount(g.Key, g.Sum(i => i.Count))).OrderByDescending(x => x.Count).ThenBy(x => x.Label)],
            [.. incidents.GroupBy(i => i.Severity).Select(g => new LabelCount(g.Key, g.Sum(i => i.Count))).OrderByDescending(x => x.Count).ThenBy(x => x.Label)]);
    }

    private static QualityIncidentResponse ToResponse(QualityIncident q) => new(
        q.Id, q.Title, q.Description, q.IncidentType, q.Severity, q.Status,
        q.ReportedByUserId, q.ReportedByUser?.Username ?? string.Empty,
        q.AssignedToUserId, q.AssignedToUser?.Username,
        q.PatientId,
        q.Patient is null ? null : $"{q.Patient.FirstName} {q.Patient.LastName}",
        q.Location, q.RootCause, q.CorrectiveAction,
        q.OccurredAtUtc, q.ReportedAtUtc, q.ResolvedAtUtc);

    private static PatientFeedbackResponse ToFeedbackResponse(PatientFeedback f, Patient? patient) => new(
        f.Id, f.PatientId,
        patient is null ? string.Empty : $"{patient.FirstName} {patient.LastName}",
        f.AppointmentId, f.OverallRating, f.StaffRating, f.FacilityRating,
        f.Comments, f.SubmittedAtUtc);
}
