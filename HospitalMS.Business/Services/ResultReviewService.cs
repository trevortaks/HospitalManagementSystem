using HospitalMS.Business.Models;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Constants;
using HospitalMS.Common.Time;
using HospitalMS.Data.Persistence;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace HospitalMS.Business.Services;

/// <param name="Kind">Lab or Imaging; null for both, as far as the role may see them.</param>
/// <param name="OrderedByUserId">Only what this doctor ordered.</param>
/// <param name="Days">How far back; orders from before reviews existed would otherwise fill the list.</param>
public sealed record ResultQuery(
    string? Kind = null, string? State = null, Guid? OrderedByUserId = null, Guid? PatientId = null, int Days = 90, int Page = 1, int PageSize = 25);

public interface IResultReviewService
{
    Task<ResultWorklist> GetWorklistAsync(ResultQuery query, CancellationToken cancellationToken = default);

    /// <summary>The signed-in doctor has seen the results. Can be done again only when a new result came in.</summary>
    Task ReviewAsync(string kind, Guid id, CancellationToken cancellationToken = default);
}

public sealed class ResultReviewService(HospitalDbContext dbContext, HospitalClock clock, ICurrentUser currentUser) : IResultReviewService
{
    private const int MaxPageSize = 100;
    private const int MaxPage = 100;

    public async Task<ResultWorklist> GetWorklistAsync(ResultQuery query, CancellationToken cancellationToken = default)
    {
        if (query.Kind is not null && !ResultKind.All.Contains(query.Kind)) throw new ArgumentException("Choose lab or imaging.");
        if (query.State is not null && !ResultState.All.Contains(query.State)) throw new ArgumentException("Choose a state from the list.");

        // The same people as for the lab and imaging pages.
        var sees = currentUser.Role switch
        {
            UserRoles.LabTechnician => new[] { ResultKind.Lab },
            UserRoles.Radiologist => [ResultKind.Imaging],
            UserRoles.Admin or UserRoles.Doctor or UserRoles.Nurse => ResultKind.All,
            _ => []
        };
        if (sees.Length == 0 || (query.Kind is not null && !sees.Contains(query.Kind)))
            throw new UnauthorizedAccessException("Your role cannot see these results.");

        var page = Math.Clamp(query.Page, 1, MaxPage);
        var pageSize = Math.Clamp(query.PageSize, 1, MaxPageSize);
        var since = clock.UtcNow.AddDays(-Math.Clamp(query.Days, 1, 3650));
        var counts = ResultState.All.ToDictionary(s => s, _ => 0);
        var items = new List<ResultItem>();
        // Waiting work is worked off from the oldest; finished work is looked up from the latest.
        var latestFirst = query.State is null or ResultState.Reviewed;

        if (sees.Contains(ResultKind.Lab) && query.Kind is null or ResultKind.Lab)
        {
            var orders = dbContext.LabOrders.AsNoTracking().Where(o => o.Status != LabOrderStatus.Cancelled && o.OrderedAtUtc >= since);
            if (query.OrderedByUserId is { } by) orders = orders.Where(o => o.OrderedByUserId == by);
            if (query.PatientId is { } patient) orders = orders.Where(o => o.PatientId == patient);
            var states = orders.Select(o => new
            {
                Order = o,
                State = o.Status == LabOrderStatus.Ordered ? ResultState.AwaitingProcessing
                    : o.Status != LabOrderStatus.Resulted ? ResultState.InProgress
                    : o.ReviewedAtUtc == null || o.ReviewedAtUtc < o.ResultedAtUtc ? ResultState.AwaitingReview
                    : ResultState.Reviewed
            });
            foreach (var count in await states.GroupBy(o => o.State).Select(g => new { g.Key, Count = g.Count() }).ToListAsync(cancellationToken))
                counts[count.Key] += count.Count;
            if (query.State is not null) states = states.Where(o => o.State == query.State);
            states = latestFirst ? states.OrderByDescending(o => o.Order.OrderedAtUtc) : states.OrderBy(o => o.Order.OrderedAtUtc);

            var rows = await states.Take(page * pageSize).Select(o => new
            {
                o.State, o.Order.Id, o.Order.PatientId, o.Order.Patient.FirstName, o.Order.Patient.LastName, o.Order.Patient.MedicalRecordNumber,
                o.Order.EncounterId, o.Order.Encounter.AppointmentId, o.Order.Panel.Name, o.Order.Priority, o.Order.Status, o.Order.OrderedAtUtc,
                o.Order.ResultedAtUtc, o.Order.ReviewedAtUtc,
                Abnormal = o.Order.Results.Any(r => r.Flag != LabResultFlag.Normal),
                By = new { o.Order.OrderedByUser.FirstName, o.Order.OrderedByUser.LastName, o.Order.OrderedByUser.Username },
                Reviewer = o.Order.ReviewedByUser == null ? null
                    : new { o.Order.ReviewedByUser.FirstName, o.Order.ReviewedByUser.LastName, o.Order.ReviewedByUser.Username }
            }).ToListAsync(cancellationToken);
            items.AddRange(rows.Select(o => new ResultItem(
                ResultKind.Lab, o.Id, o.PatientId, $"{o.FirstName} {o.LastName}", o.MedicalRecordNumber, o.EncounterId, o.AppointmentId,
                o.Name, o.Priority, o.Status, o.State, PersonName.Of(o.By.FirstName, o.By.LastName, o.By.Username), o.OrderedAtUtc,
                o.ResultedAtUtc, o.Abnormal, o.ReviewedAtUtc,
                o.Reviewer is null ? null : PersonName.Of(o.Reviewer.FirstName, o.Reviewer.LastName, o.Reviewer.Username))));
        }

        if (sees.Contains(ResultKind.Imaging) && query.Kind is null or ResultKind.Imaging)
        {
            var requests = dbContext.ImagingRequests.AsNoTracking().Where(r => r.Status != ImagingRequestStatus.Cancelled && r.RequestedAtUtc >= since);
            if (query.OrderedByUserId is { } by) requests = requests.Where(r => r.RequestedByUserId == by);
            if (query.PatientId is { } patient) requests = requests.Where(r => r.PatientId == patient);
            var states = requests.Select(r => new
            {
                Request = r,
                State = r.Status == ImagingRequestStatus.Requested ? ResultState.AwaitingProcessing
                    : r.Status != ImagingRequestStatus.Reported ? ResultState.InProgress
                    : r.ReviewedAtUtc == null ? ResultState.AwaitingReview
                    : ResultState.Reviewed
            });
            foreach (var count in await states.GroupBy(r => r.State).Select(g => new { g.Key, Count = g.Count() }).ToListAsync(cancellationToken))
                counts[count.Key] += count.Count;
            if (query.State is not null) states = states.Where(r => r.State == query.State);
            states = latestFirst ? states.OrderByDescending(r => r.Request.RequestedAtUtc) : states.OrderBy(r => r.Request.RequestedAtUtc);

            var rows = await states.Take(page * pageSize).Select(r => new
            {
                r.State, r.Request.Id, r.Request.PatientId, r.Request.Patient.FirstName, r.Request.Patient.LastName, r.Request.Patient.MedicalRecordNumber,
                r.Request.EncounterId, r.Request.Encounter.AppointmentId, r.Request.Modality, r.Request.BodyPart, r.Request.Priority, r.Request.Status,
                r.Request.RequestedAtUtc, r.Request.ReviewedAtUtc,
                ReportedAtUtc = r.Request.Report == null ? null : (DateTime?)r.Request.Report.ReportedAtUtc,
                By = new { r.Request.RequestedByUser.FirstName, r.Request.RequestedByUser.LastName, r.Request.RequestedByUser.Username },
                Reviewer = r.Request.ReviewedByUser == null ? null
                    : new { r.Request.ReviewedByUser.FirstName, r.Request.ReviewedByUser.LastName, r.Request.ReviewedByUser.Username }
            }).ToListAsync(cancellationToken);
            items.AddRange(rows.Select(r => new ResultItem(
                ResultKind.Imaging, r.Id, r.PatientId, $"{r.FirstName} {r.LastName}", r.MedicalRecordNumber, r.EncounterId, r.AppointmentId,
                $"{r.Modality} {r.BodyPart}".Trim(), r.Priority, r.Status, r.State, PersonName.Of(r.By.FirstName, r.By.LastName, r.By.Username),
                r.RequestedAtUtc, r.ReportedAtUtc, false, r.ReviewedAtUtc,
                r.Reviewer is null ? null : PersonName.Of(r.Reviewer.FirstName, r.Reviewer.LastName, r.Reviewer.Username))));
        }

        var ordered = latestFirst ? items.OrderByDescending(i => i.OrderedAtUtc) : items.OrderBy(i => i.OrderedAtUtc);
        var total = query.State is null ? counts.Values.Sum() : counts[query.State];
        return new ResultWorklist(
            new PagedResult<ResultItem>(ordered.Skip((page - 1) * pageSize).Take(pageSize).ToArray(), total, page, pageSize), counts);
    }

    public async Task ReviewAsync(string kind, Guid id, CancellationToken cancellationToken = default)
    {
        if (currentUser.Role is not (UserRoles.Doctor or UserRoles.Admin))
            throw new UnauthorizedAccessException("Only a doctor can mark results as reviewed.");

        await using var transaction = await dbContext.BeginLockedAsync([$"result:{id}"], cancellationToken);
        if (kind == ResultKind.Lab)
        {
            var order = await dbContext.LabOrders.FindAsync([id], cancellationToken)
                ?? throw new KeyNotFoundException($"Lab order '{id}' was not found.");
            Check(order.Status == LabOrderStatus.Resulted, order.ReviewedAtUtc >= order.ResultedAtUtc);
            (order.ReviewedAtUtc, order.ReviewedByUserId) = (clock.UtcNow, currentUser.Id);
        }
        else if (kind == ResultKind.Imaging)
        {
            var request = await dbContext.ImagingRequests.FindAsync([id], cancellationToken)
                ?? throw new KeyNotFoundException($"Imaging request '{id}' was not found.");
            Check(request.Status == ImagingRequestStatus.Reported, request.ReviewedAtUtc is not null);
            (request.ReviewedAtUtc, request.ReviewedByUserId) = (clock.UtcNow, currentUser.Id);
        }
        else
        {
            throw new ArgumentException("Choose lab or imaging.");
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        if (transaction is not null) await transaction.CommitAsync(cancellationToken);

        static void Check(bool hasResult, bool reviewed)
        {
            if (!hasResult) throw new InvalidOperationException("There is no result to review yet.");
            if (reviewed) throw new InvalidOperationException("These results have already been reviewed.");
        }
    }
}
