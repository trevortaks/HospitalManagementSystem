using HospitalMS.Business.Models;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Constants;
using HospitalMS.Data.Persistence;
using Microsoft.EntityFrameworkCore;

namespace HospitalMS.Business.Services;

public interface IPatientRecordService
{
    /// <summary>How much there is of each part of a patient's record; null for a part that the signed-in person may not read, and for no such patient.</summary>
    Task<PatientRecordCounts?> CountAsync(Guid patientId, CancellationToken cancellationToken = default);
}

public sealed class PatientRecordService(HospitalDbContext dbContext, ICurrentUser currentUser) : IPatientRecordService
{
    /// <summary>The same roles as for the lists themselves: even a number can say too much.</summary>
    public static readonly IReadOnlyDictionary<string, IReadOnlyList<string>> Readers = new Dictionary<string, IReadOnlyList<string>>
    {
        [PatientRecordPart.Appointments] = [UserRoles.Admin, UserRoles.Doctor, UserRoles.Nurse, UserRoles.Receptionist],
        [PatientRecordPart.Encounters] = [UserRoles.Admin, UserRoles.Doctor, UserRoles.Nurse],
        [PatientRecordPart.Prescriptions] = [UserRoles.Admin, UserRoles.Doctor, UserRoles.Pharmacist],
        [PatientRecordPart.LabOrders] = [UserRoles.Admin, UserRoles.Doctor, UserRoles.Nurse, UserRoles.LabTechnician],
        [PatientRecordPart.Imaging] = [UserRoles.Admin, UserRoles.Doctor, UserRoles.Nurse, UserRoles.Radiologist],
        [PatientRecordPart.Invoices] = [UserRoles.Admin, UserRoles.AccountsManager, UserRoles.Doctor, UserRoles.Receptionist]
    };

    public async Task<PatientRecordCounts?> CountAsync(Guid patientId, CancellationToken cancellationToken = default)
    {
        var (appointments, encounters, prescriptions) = (MayRead(PatientRecordPart.Appointments), MayRead(PatientRecordPart.Encounters), MayRead(PatientRecordPart.Prescriptions));
        var (labOrders, imaging, invoices) = (MayRead(PatientRecordPart.LabOrders), MayRead(PatientRecordPart.Imaging), MayRead(PatientRecordPart.Invoices));
        // One question to the database, which does not count what is not asked for.
        return await dbContext.Patients.Where(p => p.Id == patientId).Select(p => new PatientRecordCounts(
            appointments ? dbContext.Appointments.Count(x => x.PatientId == p.Id) : null,
            encounters ? dbContext.ClinicalEncounters.Count(x => x.PatientId == p.Id) : null,
            prescriptions ? dbContext.Prescriptions.Count(x => x.PatientId == p.Id) : null,
            labOrders ? dbContext.LabOrders.Count(x => x.PatientId == p.Id) : null,
            imaging ? dbContext.ImagingRequests.Count(x => x.PatientId == p.Id) : null,
            invoices ? dbContext.Invoices.Count(x => x.PatientId == p.Id) : null)).SingleOrDefaultAsync(cancellationToken);
    }

    private bool MayRead(string part) => currentUser.Role is { } role && Readers[part].Contains(role);
}
