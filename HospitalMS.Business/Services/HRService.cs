using System.Linq.Expressions;
using HospitalMS.Business.Models;
using HospitalMS.Common.Constants;
using HospitalMS.Common.Time;
using HospitalMS.Data.Persistence;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace HospitalMS.Business.Services;

public sealed class HRService(HospitalDbContext dbContext, HospitalClock clock) : IHRService
{
    // ── Departments ─────────────────────────────────────────────────────────

    public async Task<DepartmentResponse> CreateDepartmentAsync(
        CreateDepartmentRequest request, CancellationToken ct = default)
    {
        var exists = await dbContext.Departments
            .AnyAsync(d => d.Name == request.Name, ct);
        if (exists)
            throw new InvalidOperationException($"Department '{request.Name}' already exists.");

        var dept = new Department
        {
            Name        = request.Name,
            Description = request.Description,
            HeadUserId  = request.HeadUserId,
            CreatedAtUtc = DateTime.UtcNow
        };

        dbContext.Departments.Add(dept);
        await dbContext.SaveChangesAsync(ct);
        return await GetDeptResponse(dept.Id, ct);
    }

    public async Task<IReadOnlyList<DepartmentResponse>> GetDepartmentsAsync(CancellationToken ct = default)
    {
        return await dbContext.Departments.OrderBy(d => d.Name).Select(ToDeptResponse).ToArrayAsync(ct);
    }

    public async Task<DepartmentResponse> ToggleDepartmentActiveAsync(Guid id, CancellationToken ct = default)
    {
        var dept = await dbContext.Departments.FindAsync([id], ct)
            ?? throw new KeyNotFoundException($"Department {id} not found.");
        dept.IsActive = !dept.IsActive;
        await dbContext.SaveChangesAsync(ct);
        return await GetDeptResponse(id, ct);
    }

    // ── Employee Records ────────────────────────────────────────────────────

    public async Task<EmployeeRecordResponse> CreateEmployeeRecordAsync(
        CreateEmployeeRecordRequest request, CancellationToken ct = default)
    {
        var exists = await dbContext.EmployeeRecords
            .AnyAsync(e => e.UserId == request.UserId, ct);
        if (exists)
            throw new InvalidOperationException("Employee record already exists for this user.");

        var empNum = request.EmployeeNumber ?? await GenerateEmployeeNumberAsync(ct);

        var record = new EmployeeRecord
        {
            UserId         = request.UserId,
            DepartmentId   = request.DepartmentId,
            EmployeeNumber = empNum,
            JobTitle       = request.JobTitle,
            EmploymentType = request.EmploymentType,
            Status         = EmployeeStatus.Active,
            HiredAtUtc     = request.HiredAtUtc.ToUniversalTime(),
            Salary         = request.Salary,
            Notes          = request.Notes,
            CreatedAtUtc   = DateTime.UtcNow
        };

        dbContext.EmployeeRecords.Add(record);
        await dbContext.SaveChangesAsync(ct);
        return await GetEmployeeByIdAsync(record.Id, ct);
    }

    public async Task<IReadOnlyList<EmployeeRecordResponse>> GetEmployeesAsync(
        string? status = null, Guid? departmentId = null, Guid? userId = null, CancellationToken ct = default)
    {
        var query = dbContext.EmployeeRecords
            .Include(e => e.User)
            .Include(e => e.Department)
            .AsNoTracking()
            .AsQueryable();

        if (!string.IsNullOrEmpty(status))
            query = query.Where(e => e.Status == status);
        if (departmentId.HasValue)
            query = query.Where(e => e.DepartmentId == departmentId.Value);
        if (userId.HasValue)
            query = query.Where(e => e.UserId == userId.Value);

        var list = await query.OrderBy(e => e.EmployeeNumber).ToListAsync(ct);
        return list.Select(ToEmpResponse).ToArray();
    }

    public async Task<PagedResult<EmployeeRecordResponse>> SearchEmployeesAsync(ListQuery list, Guid? departmentId = null, CancellationToken ct = default)
    {
        IQueryable<EmployeeRecord> query = dbContext.EmployeeRecords.AsNoTracking().Include(e => e.User).Include(e => e.Department);
        if (list.Status == EmployeeFilter.Current) query = query.Where(x => x.Status != EmployeeStatus.Terminated);
        else if (!string.IsNullOrEmpty(list.Status)) query = query.Where(x => x.Status == list.Status);
        if (departmentId is { } department) query = query.Where(x => x.DepartmentId == department);
        foreach (var word in Paging.Words(list.Text))
            query = query.Where(x => x.EmployeeNumber.ToLower().Contains(word) || x.JobTitle.ToLower().Contains(word) || x.User.Username.ToLower().Contains(word)
                || (x.User.FirstName != null && x.User.FirstName.ToLower().Contains(word)) || (x.User.LastName != null && x.User.LastName.ToLower().Contains(word)));

        var sorted = list.Sort switch
        {
            "username" => query.By(x => x.User.Username, list.Desc),
            "job" => query.By(x => x.JobTitle, list.Desc),
            "department" => query.By(x => x.Department!.Name, list.Desc),
            "status" => query.By(x => x.Status, list.Desc),
            "hired" => query.By(x => x.HiredAtUtc, list.Desc),
            _ => query.By(x => x.EmployeeNumber, list.Desc)
        };
        return await sorted.ToPageAsync(list.Page, list.PageSize, ToEmpResponse, ct);
    }

    public async Task<IReadOnlyList<StaffMember>> GetStaffWithoutRecordAsync(CancellationToken ct = default) =>
        [.. (await dbContext.Users.AsNoTracking()
                .Where(u => u.IsActive && u.Role != UserRoles.Patient && !dbContext.EmployeeRecords.Any(e => e.UserId == u.Id)).ToListAsync(ct))
            .Select(u => new StaffMember(u.Id, PersonName.Of(u), u.Role)).OrderBy(s => s.Name, StringComparer.OrdinalIgnoreCase)];

    public async Task<EmployeeRecordResponse> GetEmployeeByIdAsync(Guid id, CancellationToken ct = default)
    {
        var record = await dbContext.EmployeeRecords
            .Include(e => e.User)
            .Include(e => e.Department)
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == id, ct)
            ?? throw new KeyNotFoundException($"Employee record {id} not found.");
        return ToEmpResponse(record);
    }

    public async Task<EmployeeRecordResponse> UpdateEmployeeStatusAsync(
        Guid id, UpdateEmployeeStatusRequest request, CancellationToken ct = default)
    {
        var record = await dbContext.EmployeeRecords.FindAsync([id], ct)
            ?? throw new KeyNotFoundException($"Employee record {id} not found.");

        record.Status = request.Status;
        if (request.Status == EmployeeStatus.Terminated)
            record.TerminatedAtUtc = DateTime.UtcNow;
        if (!string.IsNullOrEmpty(request.Notes))
            record.Notes = request.Notes;

        await dbContext.SaveChangesAsync(ct);
        return await GetEmployeeByIdAsync(id, ct);
    }

    // ── Leave Requests ──────────────────────────────────────────────────────

    public async Task<LeaveRequestResponse> CreateLeaveRequestAsync(
        CreateLeaveRequestRequest request, CancellationToken ct = default)
    {
        if (request.EndDate < request.StartDate)
            throw new ArgumentException("EndDate must be on or after StartDate.");

        var leave = new LeaveRequest
        {
            EmployeeRecordId = request.EmployeeRecordId,
            LeaveType        = request.LeaveType,
            StartDate        = ToUtcDate(request.StartDate),
            EndDate          = ToUtcDate(request.EndDate),
            Reason           = request.Reason,
            Status           = LeaveRequestStatus.Pending,
            RequestedAtUtc   = DateTime.UtcNow
        };

        dbContext.LeaveRequests.Add(leave);
        await dbContext.SaveChangesAsync(ct);
        return await GetLeaveResponse(leave.Id, ct);
    }

    public async Task<IReadOnlyList<LeaveRequestResponse>> GetLeaveRequestsAsync(
        string? status = null, Guid? employeeRecordId = null, CancellationToken ct = default)
    {
        var query = dbContext.LeaveRequests
            .Include(l => l.EmployeeRecord).ThenInclude(e => e.User)
            .Include(l => l.ReviewedByUser)
            .AsNoTracking()
            .AsQueryable();

        if (!string.IsNullOrEmpty(status))
            query = query.Where(l => l.Status == status);
        if (employeeRecordId.HasValue)
            query = query.Where(l => l.EmployeeRecordId == employeeRecordId.Value);

        var list = await query.OrderByDescending(l => l.RequestedAtUtc).ToListAsync(ct);
        return list.Select(ToLeaveResponse).ToArray();
    }

    public async Task<PagedResult<LeaveRequestResponse>> SearchLeaveRequestsAsync(ListQuery list, Guid? employeeRecordId = null, CancellationToken ct = default)
    {
        IQueryable<LeaveRequest> query = dbContext.LeaveRequests.AsNoTracking()
            .Include(l => l.EmployeeRecord).ThenInclude(e => e.User).Include(l => l.ReviewedByUser);
        if (!string.IsNullOrEmpty(list.Status)) query = query.Where(x => x.Status == list.Status);
        if (employeeRecordId is { } employee) query = query.Where(x => x.EmployeeRecordId == employee);
        foreach (var word in Paging.Words(list.Text))
            query = query.Where(x => x.EmployeeRecord.EmployeeNumber.ToLower().Contains(word) || x.EmployeeRecord.User.Username.ToLower().Contains(word)
                || (x.EmployeeRecord.User.FirstName != null && x.EmployeeRecord.User.FirstName.ToLower().Contains(word))
                || (x.EmployeeRecord.User.LastName != null && x.EmployeeRecord.User.LastName.ToLower().Contains(word)));

        var sorted = list.Sort switch
        {
            "employee" => query.By(x => x.EmployeeRecord.User.Username, list.Desc),
            "type" => query.By(x => x.LeaveType, list.Desc),
            "from" => query.By(x => x.StartDate, list.Desc),
            "status" => query.By(x => x.Status, list.Desc),
            "requested" => query.By(x => x.RequestedAtUtc, list.Desc),
            _ => query.OrderByDescending(x => x.RequestedAtUtc)
        };
        return await sorted.ToPageAsync(list.Page, list.PageSize, ToLeaveResponse, ct);
    }

    public async Task<LeaveRequestResponse> ReviewLeaveRequestAsync(
        Guid id, Guid reviewerUserId, ReviewLeaveRequestRequest request, CancellationToken ct = default)
    {
        var leave = await dbContext.LeaveRequests.FindAsync([id], ct)
            ?? throw new KeyNotFoundException($"Leave request {id} not found.");

        if (leave.Status != LeaveRequestStatus.Pending)
            throw new InvalidOperationException($"Leave request is already {leave.Status}.");

        leave.Status             = request.Approved ? LeaveRequestStatus.Approved : LeaveRequestStatus.Rejected;
        leave.ReviewedByUserId   = reviewerUserId;
        leave.ReviewNotes        = request.ReviewNotes;
        leave.ReviewedAtUtc      = DateTime.UtcNow;

        if (request.Approved)
        {
            var emp = await dbContext.EmployeeRecords.FindAsync([leave.EmployeeRecordId], ct);
            if (emp is not null) emp.Status = EmployeeStatus.OnLeave;
        }
        var employee = await dbContext.EmployeeRecords.Where(e => e.Id == leave.EmployeeRecordId).Select(e => e.UserId).ToListAsync(ct);
        await dbContext.NotifyAsync(NotificationKind.LeaveDecided, $"{NotificationKind.LeaveDecided}:{leave.Id:N}", employee, reviewerUserId, DateTime.UtcNow, ct, leave.Id,
            outcome: request.Approved ? NotificationOutcome.Approved : NotificationOutcome.Declined);

        await dbContext.SaveChangesAsync(ct);
        var response = await GetLeaveResponse(id, ct);
        return request.Approved ? response with { AffectedAppointments = await CountAppointmentsAsync(leave, ct) } : response;
    }

    public async Task<LeaveRequestResponse> CancelLeaveRequestAsync(Guid id, CancellationToken ct = default)
    {
        var leave = await dbContext.LeaveRequests.FindAsync([id], ct)
            ?? throw new KeyNotFoundException($"Leave request {id} not found.");

        if (leave.Status == LeaveRequestStatus.Cancelled)
            throw new InvalidOperationException("Leave request is already cancelled.");

        leave.Status = LeaveRequestStatus.Cancelled;
        await dbContext.SaveChangesAsync(ct);
        return await GetLeaveResponse(id, ct);
    }

    // ── Summary ──────────────────────────────────────────────────────────────

    public async Task<HRSummary> GetSummaryAsync(CancellationToken ct = default)
    {
        var groups = await dbContext.EmployeeRecords
            .GroupBy(e => new { Department = e.Department == null ? null : e.Department.Name, e.EmploymentType, e.Status })
            .Select(g => new { g.Key.Department, g.Key.EmploymentType, g.Key.Status, Count = g.Count() })
            .ToListAsync(ct);
        var totalDepts    = await dbContext.Departments.CountAsync(d => d.IsActive, ct);
        var pendingLeaves = await dbContext.LeaveRequests.CountAsync(l => l.Status == LeaveRequestStatus.Pending, ct);

        LabelCount[] By(Func<(string? Department, string Type), string> label) =>
            [.. groups.GroupBy(g => label((g.Department, g.EmploymentType))).Select(g => new LabelCount(g.Key, g.Sum(x => x.Count))).OrderByDescending(x => x.Count).ThenBy(x => x.Label)];
        return new HRSummary(
            groups.Sum(g => g.Count),
            groups.Where(g => g.Status == EmployeeStatus.Active).Sum(g => g.Count),
            groups.Where(g => g.Status == EmployeeStatus.OnLeave).Sum(g => g.Count),
            pendingLeaves, totalDepts, By(g => g.Department ?? "Unassigned"), By(g => g.Type));
    }

    // ── Helpers ─────────────────────────────────────────────────────────────

    /// <summary>
    /// The form sends a calendar day without a zone. It is stored as midnight UTC of that day, whatever the
    /// zone of the server, because doctors' availability reads the day back from it.
    /// </summary>
    private static DateTime ToUtcDate(DateTime value) =>
        value.Kind == DateTimeKind.Unspecified ? DateTime.SpecifyKind(value, DateTimeKind.Utc) : value.ToUniversalTime();

    private async Task<string> GenerateEmployeeNumberAsync(CancellationToken ct)
    {
        var count = await dbContext.EmployeeRecords.CountAsync(ct);
        return $"EMP-{(count + 1):D5}";
    }

    private async Task<DepartmentResponse> GetDeptResponse(Guid id, CancellationToken ct)
    {
        return await dbContext.Departments.Where(d => d.Id == id).Select(ToDeptResponse).FirstAsync(ct);
    }

    /// <summary>Upcoming appointments with this employee during the leave. They stay booked until someone reschedules them.</summary>
    private async Task<int> CountAppointmentsAsync(LeaveRequest leave, CancellationToken ct)
    {
        // Leave dates are calendar days stored as midnight UTC, whatever the hospital's time zone.
        var from = clock.Day(DateOnly.FromDateTime(leave.StartDate)).FromUtc;
        var to = clock.Day(DateOnly.FromDateTime(leave.EndDate)).ToUtc;
        var now = clock.UtcNow;
        var userId = await dbContext.EmployeeRecords.Where(e => e.Id == leave.EmployeeRecordId).Select(e => e.UserId).FirstAsync(ct);
        return await dbContext.Appointments.CountAsync(a => a.DoctorUserId == userId
            && a.ScheduledAtUtc >= from && a.ScheduledAtUtc < to && a.ScheduledAtUtc >= now
            && a.Status != AppointmentStatus.Cancelled && a.Status != AppointmentStatus.NoShow, ct);
    }

    private async Task<LeaveRequestResponse> GetLeaveResponse(Guid id, CancellationToken ct)
    {
        var leave = await dbContext.LeaveRequests
            .Include(l => l.EmployeeRecord).ThenInclude(e => e.User)
            .Include(l => l.ReviewedByUser)
            .AsNoTracking()
            .FirstAsync(l => l.Id == id, ct);
        return ToLeaveResponse(leave);
    }

    // An expression, so that the database counts the employees.
    private static readonly Expression<Func<Department, DepartmentResponse>> ToDeptResponse = d => new(
        d.Id, d.Name, d.Description,
        d.HeadUserId, d.HeadUser == null ? null : d.HeadUser.Username,
        d.IsActive, d.Employees.Count, d.CreatedAtUtc);

    private static EmployeeRecordResponse ToEmpResponse(EmployeeRecord e) => new(
        e.Id, e.UserId, e.User?.Username ?? string.Empty,
        e.User is null ? string.Empty : $"{e.User.Username}",
        e.User?.Email ?? string.Empty,
        e.DepartmentId, e.Department?.Name,
        e.EmployeeNumber, e.JobTitle, e.EmploymentType, e.Status,
        e.HiredAtUtc, e.TerminatedAtUtc, e.Salary, e.Notes, e.CreatedAtUtc);

    private static LeaveRequestResponse ToLeaveResponse(LeaveRequest l)
    {
        var days = (int)(l.EndDate - l.StartDate).TotalDays + 1;
        var name = l.EmployeeRecord?.User is null
            ? string.Empty
            : l.EmployeeRecord.User.Username;
        return new(
            l.Id, l.EmployeeRecordId, name,
            l.LeaveType, l.StartDate, l.EndDate, days,
            l.Reason, l.Status,
            l.ReviewedByUserId, l.ReviewedByUser?.Username,
            l.ReviewNotes, l.RequestedAtUtc, l.ReviewedAtUtc);
    }
}
