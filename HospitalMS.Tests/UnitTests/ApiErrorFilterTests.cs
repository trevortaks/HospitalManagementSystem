using System.Net;
using HospitalMS.Web.Filters;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;

namespace HospitalMS.Tests.UnitTests;

public sealed class ApiErrorFilterTests
{
    private static ExceptionContext Handle(HttpStatusCode? status)
    {
        var context = new ExceptionContext(
            new ActionContext(new DefaultHttpContext(), new RouteData(), new ActionDescriptor()), [])
        {
            Exception = new HttpRequestException("api", null, status)
        };
        new ApiErrorFilter().OnException(context);
        return context;
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden, "Forbidden")]
    [InlineData(HttpStatusCode.NotFound, "NotFound")]
    public void RefusedOrMissing_ShowsAPageWithTheSameStatus(HttpStatusCode status, string view)
    {
        var context = Handle(status);

        Assert.True(context.ExceptionHandled);
        var result = Assert.IsType<ViewResult>(context.Result);
        Assert.Equal(view, result.ViewName);
        Assert.Equal((int)status, result.StatusCode);
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(null)]
    public void RealFailures_AreNotHidden(HttpStatusCode? status)
        => Assert.False(Handle(status).ExceptionHandled);
}
