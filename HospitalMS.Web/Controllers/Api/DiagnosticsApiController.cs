using HospitalMS.Data.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HospitalMS.Web.Controllers.Api;

[ApiController]
[Route("diagnostics")]
public sealed class DiagnosticsApiController(HospitalDbContext dbContext) : ControllerBase
{
    [HttpGet("database")]
    public async Task<IActionResult> Database(CancellationToken cancellationToken)
    {
        var canConnect = await dbContext.Database.CanConnectAsync(cancellationToken);

        if (!canConnect)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new
            {
                status = "Unavailable",
                database = dbContext.Database.GetDbConnection().Database
            });
        }

        return Ok(new
        {
            status = "Healthy",
            database = dbContext.Database.GetDbConnection().Database,
            provider = dbContext.Database.ProviderName
        });
    }
}
