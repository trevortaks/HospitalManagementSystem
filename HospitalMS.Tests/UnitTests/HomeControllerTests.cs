using System.Text;
using HospitalMS.Web.Controllers;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;

namespace HospitalMS.Tests.UnitTests;

public sealed class HomeControllerTests
{
    [Fact]
    public void Index_ShowsTheHomePageToVisitors()
        => Assert.IsType<ViewResult>(ControllerWithToken(null).Index());

    [Fact]
    public void Index_SendsSignedInUsersToTheirDashboard()
    {
        var redirect = Assert.IsType<RedirectToActionResult>(ControllerWithToken("token").Index());
        Assert.Equal(("Dashboard", "Index"), (redirect.ControllerName, redirect.ActionName));
    }

    private static HomeController ControllerWithToken(string? token)
    {
        var value = token is null ? null : Encoding.UTF8.GetBytes(token);
        var session = new Mock<ISession>();
        session.Setup(s => s.TryGetValue("jwt_token", out value)).Returns(value is not null);
        return new HomeController
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { Session = session.Object } }
        };
    }
}
