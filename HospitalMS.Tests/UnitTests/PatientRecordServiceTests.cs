using System.Reflection;
using HospitalMS.API.Controllers;
using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Constants;
using HospitalMS.Data.Persistence;

namespace HospitalMS.Tests.UnitTests;

public sealed class PatientRecordServiceTests : IntegrationTestBase
{
    private Guid _patientId;

    protected override async Task SeedAsync(HospitalDbContext context)
    {
        var (patient, doctor) = (TestFixtures.CreatePatient(), TestFixtures.CreateUser());
        var encounter = TestFixtures.CreateEncounter(patientId: patient.Id, attendingDoctorId: doctor.Id);
        context.AddRange(patient, doctor, encounter, TestFixtures.CreateInvoice(patientId: patient.Id, createdByUserId: doctor.Id));
        await context.SaveChangesAsync();
        _patientId = patient.Id;
    }

    public static TheoryData<string, Type> Lists => new()
    {
        { PatientRecordPart.Appointments, typeof(AppointmentsController) }, { PatientRecordPart.Encounters, typeof(EncountersController) },
        { PatientRecordPart.Prescriptions, typeof(PrescriptionsController) }, { PatientRecordPart.LabOrders, typeof(LabOrdersController) },
        { PatientRecordPart.Imaging, typeof(ImagingController) }, { PatientRecordPart.Invoices, typeof(InvoicesController) }
    };

    [Theory, MemberData(nameof(Lists))]
    public void ANumber_IsForThoseWhoMayReadTheList(string part, Type controller) =>
        Assert.Equal(controller.GetCustomAttribute<RoleBasedAuthAttribute>()!.Roles!.Split(',').Order(), PatientRecordService.Readers[part].Order());

    [Theory]
    [InlineData(UserRoles.Doctor, 1, 1)]
    [InlineData(UserRoles.Receptionist, null, 1)] // no clinical records
    [InlineData(UserRoles.Nurse, 1, null)] // no invoices
    [InlineData(UserRoles.Patient, null, null)]
    [InlineData("Made up", null, null)]
    public async Task Counts_LeaveOutWhatTheRoleMayNotRead(string role, int? encounters, int? invoices)
    {
        var counts = await new PatientRecordService(Context, new TestUser(Guid.NewGuid(), role)).CountAsync(_patientId);

        Assert.Equal((encounters, invoices), (counts!.Encounters, counts.Invoices));
    }

    [Fact]
    public async Task NoSuchPatient_HasNoCounts() => Assert.Null(await new PatientRecordService(Context, TestUser.Admin).CountAsync(Guid.NewGuid()));
}
