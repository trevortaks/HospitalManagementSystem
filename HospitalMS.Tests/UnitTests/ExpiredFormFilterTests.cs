using HospitalMS.Web.Filters;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Routing;
using Moq;

namespace HospitalMS.Tests.UnitTests;

public sealed class ExpiredFormFilterTests
{
    private readonly DefaultHttpContext _http = new();
    private readonly Mock<ITempDataProvider> _store = new();
    private readonly TempDataDictionary _tempData;

    public ExpiredFormFilterTests()
    {
        _http.Request.Host = new HostString("hospital.test");
        _tempData = new TempDataDictionary(_http, _store.Object);
    }

    private IActionResult Handle(IActionResult result)
    {
        var factory = Mock.Of<ITempDataDictionaryFactory>(f => f.GetTempData(_http) == _tempData);
        var context = new ResultExecutingContext(
            new ActionContext(_http, new RouteData(), new ActionDescriptor()), [], result, new object());
        new ExpiredFormFilter(factory).OnResultExecuting(context);
        return context.Result;
    }

    [Theory]
    [InlineData("https://hospital.test/patients/edit/1?tab=2", "/patients/edit/1?tab=2")]
    [InlineData("https://evil.test/patients", "/")]
    [InlineData("https://hospital.test//evil.test", "/")]
    [InlineData("", "/")]
    public void RefusedForm_GoesBackToItsPageOnThisSite_WithAMessage(string referer, string expected)
    {
        _http.Request.Headers.Referer = referer;

        var redirect = Assert.IsType<LocalRedirectResult>(Handle(new AntiforgeryValidationFailedResult()));

        Assert.Equal(expected, redirect.Url);
        _store.Verify(s => s.SaveTempData(_http, It.Is<IDictionary<string, object>>(
            saved => (string)saved["Error"] == ExpiredFormFilter.Message)));
    }

    [Fact]
    public void RefusedScriptRequest_KeepsItsErrorStatus()
    {
        _http.Request.Headers.XRequestedWith = "fetch";
        Assert.IsType<AntiforgeryValidationFailedResult>(Handle(new AntiforgeryValidationFailedResult()));
    }

    [Fact]
    public void OtherResults_AreLeftAlone()
    {
        var result = new BadRequestResult();
        Assert.Same(result, Handle(result));
    }
}
