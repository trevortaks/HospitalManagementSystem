using System.Security.Claims;
using HospitalMS.API.Controllers;
using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;

namespace HospitalMS.Tests.UnitTests;

public sealed class HRControllerTests
{
    [Fact]
    public async Task ReviewLeaveRequest_ReadsTheReviewerIdFromTheMappedNameIdentifierClaim()
    {
        // The JWT handler maps "sub" to NameIdentifier, so no "sub" claim reaches the controller.
        var reviewerId = Guid.NewGuid();
        var service = new Mock<IHRService>();
        var controller = new HRController(service.Object)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, reviewerId.ToString())], "Test"))
                }
            }
        };
        var leaveId = Guid.NewGuid();
        var request = new ReviewLeaveRequestRequest(Approved: true);

        var result = await controller.ReviewLeaveRequest(leaveId, request, CancellationToken.None);

        Assert.IsType<OkObjectResult>(result);
        service.Verify(s => s.ReviewLeaveRequestAsync(leaveId, reviewerId, request, It.IsAny<CancellationToken>()), Times.Once);
    }
}
