using System.Net;
using HospitalMS.Common.Constants;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace HospitalMS.Tests.IntegrationTests;

/// <summary>A stay in the hospital through the pages: the nurse admits, the doctor approves, the nurse lets the patient go.</summary>
public sealed class InpatientWorkflowTests() : WebWorkflow("Africa/Harare")
{
    [PostgresFact]
    public async Task FromAdmission_ToThePrintedSummary()
    {
        var record = await AddAsync(TestFixtures.CreatePatient(firstName: "Jane"));
        var doctor = await AddStaffAsync("dr.banda", UserRoles.Doctor);
        var nurse = await AddStaffAsync("sister", UserRoles.Nurse);
        await AddStaffAsync("boss", UserRoles.Admin);
        await AddStaffAsync("desk", UserRoles.Receptionist);
        var ward = await AddAsync(TestFixtures.CreateWard(name: "Ward 1", wardType: WardType.General));
        var bed = await AddAsync(TestFixtures.CreateBed(wardId: ward.Id, bedNumber: "A1"));
        var second = await AddAsync(TestFixtures.CreateBed(wardId: ward.Id, bedNumber: "A2"));
        var medication = await AddAsync(TestFixtures.CreateMedication());
        await AddAsync(TestFixtures.CreateChargeItem(code: "BED", description: "Bed", unitPrice: 30));

        var boss = await SignInAsync("boss");
        const string prices = "/billing/automatic-charges?source=Accommodation";
        Assert.Contains(WardType.General, await boss.OpenAsync(prices));
        Assert.Contains("Prices saved.", await boss.SubmitAsync(prices, "/billing/automatic-charges",
            ("source", "Accommodation"), ("page", "1"), ("keys", WardType.General), ("previous", ""), ("codes", "BED")));

        // Admission: a refused form keeps what was entered.
        var sister = await SignInAsync("sister");
        var admit = $"/inpatients/admit?patientId={record.Id}&bedId={bed.Id}";
        var page = await sister.SubmitAsync(admit, "/inpatients/admit", ("PatientId", record.Id.ToString()), ("bedId", bed.Id.ToString()), ("doctorUserId", ""), ("reason", "Pneumonia"));
        Assert.Contains("alert-danger", page);
        Assert.Contains("Pneumonia</textarea>", page);
        page = await sister.SubmitAsync(admit, "/inpatients/admit",
            ("PatientId", record.Id.ToString()), ("bedId", bed.Id.ToString()), ("doctorUserId", doctor.Id.ToString()), ("reason", "Pneumonia"));
        Assert.Contains("Patient admitted.", page);
        Admission stay;
        await using (var context = CreateContext()) stay = await context.Admissions.SingleAsync();
        Assert.Equal(nurse.Id, stay.AdmittedByUserId);
        var url = $"/inpatients/{stay.Id}";

        // Medication with times, a dose of now, and a mistake taken back.
        var prescription = await AddAsync(TestFixtures.CreatePrescription(encounterId: stay.EncounterId, patientId: record.Id, prescribedByUserId: doctor.Id, medicationId: medication.Id));
        var root = $"/inpatients/medication/{prescription.Id}";
        page = await sister.SubmitAsync(url, $"{root}/times", ("times", "8:00, 14.00"), ("previous", ""), ("returnUrl", url));
        Assert.DoesNotContain("Times saved.", page);
        page = await sister.SubmitAsync(url, $"{root}/times", ("times", "20:00, 08:00"), ("previous", ""), ("returnUrl", url));
        Assert.Contains("Times saved.", page);
        Assert.Contains("08:00, 20:00", page);
        Assert.Contains("Amoxicillin", await sister.OpenAsync($"/inpatients/medication?wardId={ward.Id}"));
        page = await sister.SubmitAsync(url, $"{root}/doses", ("doseId", Guid.NewGuid().ToString()), ("due", ""), ("status", "Given"), ("happenedAt", ""), ("remark", ""), ("returnUrl", url));
        Assert.Contains("Dose recorded.", page);
        MedicationDose dose;
        await using (var context = CreateContext()) dose = await context.MedicationDoses.SingleAsync();
        page = await sister.SubmitAsync(url, $"/inpatients/medication/doses/{dose.Id}/void", ("reason", "Wrong patient"), ("returnUrl", url));
        Assert.Contains("Marked as wrong by", page);

        Assert.Contains("Note saved.", await sister.SubmitAsync(url, $"{url}/notes", ("text", "Slept well")));
        Assert.Contains("Patient transferred.", await sister.SubmitAsync(url, $"{url}/transfer", ("bedId", second.Id.ToString()), ("reason", "Window")));

        // Only the doctor discharges; the encounter cannot be closed instead.
        Assert.DoesNotContain("Patient has left", await sister.OpenAsync(url));
        Assert.DoesNotContain("Close Encounter", await sister.OpenAsync($"/encounters/{stay.EncounterId}"));
        var banda = await SignInAsync("dr.banda");
        var discharge = $"{url}/discharge";
        page = await banda.SubmitAsync(discharge, discharge, ("Version", await VersionAsync()), ("DischargeType", "Home"), ("FinalDiagnosis", "Pneumonia"), ("HospitalCourse", ""), ("Approve", "true"));
        Assert.Contains("alert-danger", page);
        var before = await VersionAsync();
        Assert.Contains("Draft saved.", await banda.SubmitAsync(discharge, discharge, ("Version", before), ("FinalDiagnosis", "Pneumonia"), ("Approve", "false")));
        page = await banda.SubmitAsync(discharge, discharge, ("Version", before), ("FinalDiagnosis", "Something older"), ("Approve", "false")); // an old tab
        Assert.Contains("alert-danger", page);
        page = await banda.SubmitAsync(discharge, discharge, ("Version", await VersionAsync()), ("DischargeType", "Home"), ("FinalDiagnosis", "Pneumonia"),
            ("HospitalCourse", "Antibiotics"), ("FollowUp", "Rest"), ("Approve", "true"));
        Assert.Contains("Discharge approved.", page);

        // The bill is shown and does not block.
        page = await sister.OpenAsync(url);
        Assert.Contains("30.00 not invoiced yet", page);
        Assert.Contains("The patient has left.", await sister.SubmitAsync(url, $"{url}/left"));
        page = await sister.OpenAsync($"{url}/summary");
        Assert.Contains("Antibiotics", page);
        Assert.Contains("Approved by", page);
        Assert.Contains("Antibiotics", await ReadPdfAsync(sister, $"{url}/summary/pdf"));
        Assert.Contains("Jane", await sister.OpenAsync("/inpatients/past?text=jane"));

        // The bed is used again once it has been cleaned.
        var wardPage = $"/beds/wards/{ward.Id}";
        page = await sister.SubmitAsync(wardPage, $"/beds/beds/{second.Id}/status?wardId={ward.Id}", ("status", "Available"));
        await using (var context = CreateContext()) Assert.Equal(BedStatus.Available, (await context.Beds.SingleAsync(b => b.Id == second.Id)).Status);

        var desk = await SignInAsync("desk");
        Assert.DoesNotContain("/inpatients", await desk.OpenAsync(wardPage));
        foreach (var path in new[] { "/inpatients", url, admit, "/inpatients/medication", "/inpatients/past", $"{url}/summary" })
            Assert.Equal(HttpStatusCode.Forbidden, await desk.StatusAsync(path));
        Assert.Equal(HttpStatusCode.Forbidden, await sister.StatusAsync(discharge));
        Assert.Equal(HttpStatusCode.Forbidden, await sister.SubmitStatusAsync(url, $"{url}/withdraw-approval"));
        Assert.Equal(HttpStatusCode.Forbidden, await boss.SubmitStatusAsync(url, $"{url}/notes", ("text", "Written by an Admin")));
        Assert.Equal(HttpStatusCode.Forbidden, await banda.SubmitStatusAsync(url, $"{url}/left"));

        async Task<string> VersionAsync()
        {
            await using var context = CreateContext();
            return (await context.Admissions.SingleAsync()).Version.ToString();
        }
    }
}
