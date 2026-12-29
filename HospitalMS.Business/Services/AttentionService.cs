using HospitalMS.Business.Models;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Constants;
using HospitalMS.Data.Persistence;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace HospitalMS.Business.Services;

public interface IAttentionService
{
    /// <summary>What waits for the signed-in person, by their role. Only what there is any of.</summary>
    Task<IReadOnlyList<AttentionItem>> GetAsync(CancellationToken cancellationToken = default);
}

/// <summary>Counted afresh each time, with the rules of the pages they lead to, so there is nothing to mark as read.</summary>
public sealed class AttentionService(
    HospitalDbContext dbContext, IResultReviewService results, IVisitQueueService visits, IBackupStatusService backups, ICurrentUser currentUser) : IAttentionService
{
    public async Task<IReadOnlyList<AttentionItem>> GetAsync(CancellationToken cancellationToken = default)
    {
        string[] kinds = currentUser.Role switch
        {
            UserRoles.Doctor => [AttentionKind.PatientsWaiting, AttentionKind.ResultsToReview],
            UserRoles.Nurse => [AttentionKind.PatientsToTriage, AttentionKind.PatientsLeaving],
            UserRoles.Receptionist => [AttentionKind.PatientLinks],
            UserRoles.LabTechnician or UserRoles.Radiologist => [AttentionKind.TestsToProcess],
            UserRoles.Pharmacist => [AttentionKind.PrescriptionsToDispense, AttentionKind.StockShortages],
            UserRoles.AccountsManager => [AttentionKind.DraftInvoices, AttentionKind.UnbilledVisits, AttentionKind.MoneyToApprove, AttentionKind.RefundsToReturn, AttentionKind.ShiftsToReview],
            UserRoles.HRManager => [AttentionKind.LeaveRequests],
            UserRoles.Admin => [AttentionKind.PatientLinks, AttentionKind.StockShortages, AttentionKind.LeaveRequests, AttentionKind.MoneyToApprove, AttentionKind.ShiftsToReview, AttentionKind.BackupProblems, AttentionKind.MessagesFailed],
            _ => []
        };

        var items = new List<AttentionItem>();
        foreach (var kind in kinds)
            if (await CountAsync(kind, cancellationToken) is > 0 and var count) items.Add(new AttentionItem(kind, count));
        return items;
    }

    private Task<int> CountAsync(string kind, CancellationToken cancellationToken) => kind switch
    {
        AttentionKind.PatientsWaiting => CountVisitsAsync(AppointmentStatus.WaitingForDoctor, currentUser.Id, cancellationToken),
        AttentionKind.PatientsToTriage => CountVisitsAsync(AppointmentStatus.CheckedIn, null, cancellationToken),
        AttentionKind.ResultsToReview => CountResultsAsync(ResultState.AwaitingReview, currentUser.Id, cancellationToken),
        AttentionKind.TestsToProcess => CountResultsAsync(ResultState.AwaitingProcessing, null, cancellationToken),
        AttentionKind.PatientsLeaving => dbContext.Admissions.CountAsync(a => a.Status == AdmissionStatus.DischargeApproved, cancellationToken),
        AttentionKind.PatientLinks => dbContext.PatientLinkRequests.CountAsync(r => r.Status == PatientLinkStatus.Pending, cancellationToken),
        AttentionKind.PrescriptionsToDispense => dbContext.Prescriptions.CountAsync(p => p.Status == PrescriptionStatus.Active, cancellationToken),
        AttentionKind.StockShortages => dbContext.StockShortages.CountAsync(s => s.ResolvedAtUtc == null, cancellationToken),
        AttentionKind.DraftInvoices => dbContext.Invoices.CountAsync(i => i.Status == InvoiceStatus.Draft, cancellationToken),
        AttentionKind.UnbilledVisits => CountUnbilledAsync(cancellationToken),
        AttentionKind.MoneyToApprove => CountMoneyToApproveAsync(cancellationToken),
        AttentionKind.RefundsToReturn => dbContext.Refunds.CountAsync(r => r.Kind == RefundKind.Refund && r.Status == RefundStatus.Approved, cancellationToken),
        AttentionKind.ShiftsToReview => CountShiftsAsync(cancellationToken),
        AttentionKind.LeaveRequests => dbContext.LeaveRequests.CountAsync(l => l.Status == LeaveRequestStatus.Pending, cancellationToken),
        AttentionKind.BackupProblems => CountBackupProblemsAsync(cancellationToken),
        AttentionKind.MessagesFailed => dbContext.OutboxMessages.CountAsync(m => m.Status == OutboxStatus.Failed, cancellationToken),
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null)
    };

    /// <summary>Refunds, reversals and credit notes that this person has the authority to decide on.</summary>
    private async Task<int> CountMoneyToApproveAsync(CancellationToken cancellationToken)
    {
        var policy = await dbContext.GetFinancePolicyAsync(cancellationToken);
        var open = await dbContext.Refunds.Where(r => r.Status == RefundStatus.Requested).Select(r => new { r.Amount, r.RequestedByUserId }).ToListAsync(cancellationToken);
        open.AddRange(await dbContext.CreditNotes.Where(n => n.Status == CreditNoteStatus.Requested).Select(n => new { n.Amount, n.RequestedByUserId }).ToListAsync(cancellationToken));
        return open.Count(o => policy.WhyNotApprove(currentUser, o.Amount, o.RequestedByUserId) is null);
    }

    private async Task<int> CountShiftsAsync(CancellationToken cancellationToken)
    {
        var own = (await dbContext.GetFinancePolicyAsync(cancellationToken)).AllowOwnApproval;
        return await dbContext.CashierShifts.CountAsync(s => s.Status == ShiftStatus.Closed && (own || s.UserId != currentUser.Id), cancellationToken);
    }

    private async Task<int> CountVisitsAsync(string status, Guid? doctorId, CancellationToken cancellationToken) =>
        (await visits.GetBoardAsync(null, doctorId, [status], null, cancellationToken)).Count(status);

    private async Task<int> CountResultsAsync(string state, Guid? orderedBy, CancellationToken cancellationToken) =>
        (await results.GetWorklistAsync(new ResultQuery(State: state, OrderedByUserId: orderedBy, PageSize: 1), cancellationToken)).Page.Total;

    private async Task<int> CountBackupProblemsAsync(CancellationToken cancellationToken) =>
        (await backups.GetAsync(cancellationToken)).Problems.Count;

    private async Task<int> CountUnbilledAsync(CancellationToken cancellationToken) =>
        (await visits.GetUnbilledAsync(30, cancellationToken)).Count;
}
