using HospitalMS.Business.Models;

namespace HospitalMS.Web.Models;

/// <summary>The patient a form's search box starts with, if any (Views/Shared/_PatientPicker).</summary>
public sealed record PatientPicker(Guid? Id = null, string? Label = null)
{
    public static string LabelFor(PatientSearchResult p) => $"{p.Name} ({p.MedicalRecordNumber})";
}
