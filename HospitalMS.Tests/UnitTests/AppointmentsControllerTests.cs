using System.Security.Claims;
using HospitalMS.API.Controllers;
using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;

namespace HospitalMS.Tests.UnitTests;

public sealed class AppointmentsControllerTests
{
    [Fact]
    public async Task RecordVitals_ReadsTheUserIdFromTheMappedNameIdentifierClaim()
    {
        // The JWT handler maps "sub" to NameIdentifier, so no "sub" claim reaches the controller.
        var userId = Guid.NewGuid();
        var service = new Mock<IAppointmentService>();
        var controller = new AppointmentsController(service.Object)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, userId.ToString())], "Test"))
                }
            }
        };
        var appointmentId = Guid.NewGuid();
        var request = new RecordAppointmentVitalsRequest(HeartRateBpm: 72);

        var result = await controller.RecordVitals(appointmentId, request, CancellationToken.None);

        Assert.IsType<OkObjectResult>(result);
        service.Verify(s => s.RecordVitalsAsync(appointmentId, userId, request, It.IsAny<CancellationToken>()), Times.Once);
    }
}
