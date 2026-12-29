using HospitalMS.Business.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.API.Controllers;

/// <summary>The logo on documents, for everyone who is signed in: patients see it on their own documents as well.</summary>
[ApiController]
[Route("api/hospital-logo")]
[Authorize]
public sealed class HospitalLogoController(IHospitalSettingsService settings) : ControllerBase
{
    [HttpGet("{version:long}")]
    public async Task<IActionResult> Get(long version, CancellationToken cancellationToken)
    {
        if (await settings.OpenLogoAsync(version, cancellationToken) is not { } logo) return NotFound();
        Response.Headers.CacheControl = "private, max-age=86400, immutable"; // a saved version never changes
        return File(logo.Content, logo.ContentType);
    }
}
