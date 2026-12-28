using HospitalMS.Business.Models;

namespace HospitalMS.Web.Models;

public sealed class PatientDetailViewModel
{
    public PatientResponse Patient { get; init; } = null!;
    public required PatientRecordCounts Counts { get; init; }

    /// <summary>The tab that is open at first; the others load when someone opens them.</summary>
    public required PatientRecords Appointments { get; init; }
}
