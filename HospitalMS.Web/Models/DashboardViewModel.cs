using HospitalMS.Business.Models;

namespace HospitalMS.Web.Models;

public sealed class DashboardViewModel
{
    public int TotalPatients { get; init; }
    public int TotalDoctors { get; init; }
    public int TotalNurses { get; init; }
    public int TotalStaff { get; init; }
    public IReadOnlyList<PatientResponse> RecentPatients { get; init; } = [];
    public IReadOnlyList<UserSummary> RecentStaff { get; init; } = [];
    public DashboardSummary? Summary { get; init; }
    public HRSummary? HRSummary { get; init; }
}

public sealed class DoctorDashboardViewModel
{
    public StaffMember Doctor { get; init; } = null!;
    public required VisitBoard Today { get; init; }
    /// <summary>The latest few, and how many there are.</summary>
    public required PagedResult<EncounterResponse> OpenEncounters { get; init; }
    public int TotalPatientsSeen { get; init; }
}

public sealed class PatientDashboardViewModel
{
    public PortalDashboardResponse Dashboard { get; init; } = null!;
    public PortalAppointmentResponse? NextAppointment { get; init; }
}
