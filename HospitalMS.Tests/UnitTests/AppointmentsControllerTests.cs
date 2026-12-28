using System.Security.Claims;
using HospitalMS.API.Controllers;
using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using HospitalMS.Common.Constants;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;

namespace HospitalMS.Tests.UnitTests;

public sealed class AppointmentsControllerTests
{
    private static ControllerContext SignedIn(string role) => new()
    {
        HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Role, role)], "Test")) }
    };

    [Theory]
    [InlineData(UserRoles.Receptionist, "CheckedIn", true)]
    [InlineData(UserRoles.Receptionist, "InTriage", false)]
    [InlineData(UserRoles.Receptionist, "InProgress", false)]
    [InlineData(UserRoles.Nurse, "InTriage", true)]
    [InlineData(UserRoles.Nurse, "Confirmed", false)]
    [InlineData(UserRoles.Nurse, "Completed", false)]
    [InlineData(UserRoles.Doctor, "Completed", true)]
    public async Task PatchStatus_IsLimitedByRole(string role, string status, bool allowed)
    {
        var service = new Mock<IAppointmentService>();
        var controller = new AppointmentsController(service.Object, Mock.Of<IEncounterService>()) { ControllerContext = SignedIn(role) };
        var result = await controller.PatchStatus(Guid.NewGuid(), new PatchAppointmentStatusRequest(status), CancellationToken.None);

        Assert.Equal(allowed, result is not ForbidResult);
        service.Verify(s => s.PatchStatusAsync(It.IsAny<Guid>(), It.IsAny<PatchAppointmentStatusRequest>(), It.IsAny<CancellationToken>()),
            allowed ? Times.Once : Times.Never);
    }

    [Fact]
    public async Task RecordVitals_ReadsTheUserIdFromTheMappedNameIdentifierClaim()
    {
        // The JWT handler maps "sub" to NameIdentifier, so no "sub" claim reaches the controller.
        var userId = Guid.NewGuid();
        var service = new Mock<IAppointmentService>();
        var controller = new AppointmentsController(service.Object, Mock.Of<IEncounterService>())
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

    [Theory]
    [InlineData("InProgress", 0, 1)]
    [InlineData("InProgress", 1, 0)]
    [InlineData("Confirmed", 0, 0)]
    public async Task PatchStatus_OpensAnEncounter_OnlyWhenStartingWithoutOne(string status, int existing, int expectedOpened)
    {
        var id = Guid.NewGuid();
        var encounters = new Mock<IEncounterService>();
        encounters.Setup(s => s.GetAllAsync(null, null, null, id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EncounterResponse[existing]);
        var controller = new AppointmentsController(Mock.Of<IAppointmentService>(), encounters.Object) { ControllerContext = SignedIn(UserRoles.Doctor) };

        await controller.PatchStatus(id, new PatchAppointmentStatusRequest(status), CancellationToken.None);

        encounters.Verify(s => s.OpenForAppointmentAsync(id, It.IsAny<CancellationToken>()), Times.Exactly(expectedOpened));
    }
}
