using System.Security.Claims;
using HospitalMS.API.Controllers;
using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using HospitalMS.Common.Constants;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;

namespace HospitalMS.Tests.UnitTests;

public sealed class StaffControllerTests
{
    [Theory]
    [InlineData(UserRoles.Nurse, 2)]
    [InlineData(UserRoles.Patient, 1)]
    public async Task GetAll_ShowsPatientsOnlyDoctors(string role, int expected)
    {
        var service = new Mock<IUserService>();
        StaffMember[] everyone = [new(Guid.NewGuid(), "Doc", UserRoles.Doctor), new(Guid.NewGuid(), "Nina", UserRoles.Nurse)];
        service.Setup(s => s.GetStaffAsync(It.IsAny<IReadOnlyCollection<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyCollection<string>? roles, CancellationToken _) => [.. everyone.Where(s => roles!.Contains(s.Role))]);
        var controller = new StaffController(service.Object)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Role, role)], "test"))
                }
            }
        };

        var result = Assert.IsType<OkObjectResult>(await controller.GetAll([UserRoles.Doctor, UserRoles.Nurse], CancellationToken.None));

        var staff = Assert.IsAssignableFrom<IEnumerable<StaffMember>>(result.Value).ToList();
        Assert.Equal(expected, staff.Count);
        Assert.Contains(staff, s => s.Role == UserRoles.Doctor);
    }
}
