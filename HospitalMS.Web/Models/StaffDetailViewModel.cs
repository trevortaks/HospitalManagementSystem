using HospitalMS.Business.Models;

namespace HospitalMS.Web.Models;

/// <summary>The doctors or the nurses, and how many there are in all.</summary>
public sealed record StaffListPage(ListPage<UserSummary> List, RoleCount Count);

public sealed class StaffDetailViewModel
{
    public UserSummary Staff { get; init; } = null!;
    public EmployeeRecordResponse? EmployeeRecord { get; init; }
    /// <summary>The latest few; null for staff who have no appointments.</summary>
    public PagedResult<AppointmentResponse>? Appointments { get; init; }
    public required PagedResult<EncounterResponse> Encounters { get; init; }
    public PagedResult<LeaveRequestResponse>? LeaveRequests { get; init; }
}
