using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Constants;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.API.Controllers;

/// <summary>
/// Just enough about patients and their encounters to pick one in a form. Accounts staff need this for
/// invoices but may not open the records, so nothing clinical is returned.
/// </summary>
[ApiController]
[Route("api/pick-lists/patients")]
[RoleBasedAuth(UserRoles.Admin, UserRoles.Doctor, UserRoles.Nurse, UserRoles.Receptionist, UserRoles.AccountsManager)]
public sealed class PickListsController(IPatientService patientService, IEncounterService encounterService) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> SearchPatients([FromQuery] string? q, CancellationToken cancellationToken)
        => Ok(await patientService.SearchAsync(q, cancellationToken));

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetPatient(Guid id, CancellationToken cancellationToken)
        => await patientService.GetByIdAsync(id, cancellationToken) is { } p
            ? Ok(new PatientSearchResult(p.Id, $"{p.FirstName} {p.LastName}", p.MedicalRecordNumber, p.DateOfBirth))
            : NotFound();

    [HttpGet("{id:guid}/encounters")]
    public async Task<IActionResult> GetEncounters(Guid id, CancellationToken cancellationToken)
        => Ok(await encounterService.GetChoicesAsync(id, cancellationToken));
}
