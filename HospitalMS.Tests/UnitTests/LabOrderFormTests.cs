using System.Net;
using System.Net.Http.Json;
using System.Text;
using HospitalMS.Business.Models;
using HospitalMS.Web.Controllers;
using HospitalMS.Web.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;

namespace HospitalMS.Tests.UnitTests;

public sealed class LabOrderFormTests
{
    private static readonly Guid DoctorId = Guid.NewGuid();
    private readonly EncounterResponse _open = Encounter(isClosed: false);
    private readonly EncounterResponse _closed = Encounter(isClosed: true);
    private readonly FakeApi _api = new();

    public LabOrderFormTests()
    {
        _api.Responses["/api/lab-panels?activeOnly=true"] = Array.Empty<LabOrderPanelResponse>();
        _api.Responses[$"/api/encounters/{_open.Id}"] = _open;
        _api.Responses[$"/api/encounters/{_closed.Id}"] = _closed;
        _api.Responses["/api/encounters?isClosed=false"] = new[] { _open };
        _api.Responses["/api/lab-orders"] = new { };
    }

    [Fact]
    public async Task Get_ForADoctorWithAnOpenEncounter_PreselectsTheEncounterAndTheDoctor()
    {
        var view = Assert.IsType<ViewResult>(await Controller().CreateOrder(_open.Id, _open.PatientId, default));

        Assert.Equal(_open.Id, Picker(view).Selected?.Id);
        Assert.Equal(DoctorId, Assert.IsType<CreateLabOrderRequest>(view.Model).OrderedByUserId);
        // /api/users answers 403 for doctors, who are then offered themselves.
        Assert.Equal(DoctorId, Assert.Single((IReadOnlyList<UserSummary>)view.ViewData["Doctors"]!).Id);
    }

    [Fact]
    public async Task Get_WithoutAnEncounter_ListsOpenEncounters()
    {
        var view = Assert.IsType<ViewResult>(await Controller().CreateOrder(null, null, default));

        Assert.Null(Picker(view).Selected);
        Assert.Equal(_open.Id, Assert.Single(Picker(view).OpenEncounters).Id);
    }

    [Fact]
    public async Task Post_TakesThePatientFromTheEncounter()
    {
        var request = new CreateLabOrderRequest(_open.Id, Guid.NewGuid(), DoctorId, Guid.NewGuid());

        Assert.IsType<RedirectToActionResult>(await Controller().CreateOrder(request, default));

        Assert.Equal(_open.PatientId, _api.Posted?.PatientId);
    }

    [Fact]
    public async Task Post_ForAClosedEncounter_IsRejectedWithThePickList()
    {
        var controller = Controller();
        var request = new CreateLabOrderRequest(_closed.Id, _closed.PatientId, DoctorId, Guid.NewGuid());

        var view = Assert.IsType<ViewResult>(await controller.CreateOrder(request, default));

        Assert.Null(_api.Posted);
        Assert.True(controller.ModelState.ContainsKey("EncounterId"));
        Assert.Single(Picker(view).OpenEncounters);
    }

    private static EncounterPicker Picker(ViewResult view) => Assert.IsType<EncounterPicker>(view.ViewData["EncounterPicker"]);

    private LabController Controller()
    {
        var factory = new Mock<IHttpClientFactory>();
        factory.Setup(f => f.CreateClient(It.IsAny<string>()))
            .Returns(() => new HttpClient(_api, disposeHandler: false) { BaseAddress = new Uri("http://api") });

        var session = new Mock<ISession>();
        foreach (var (key, text) in new[] { ("userId", DoctorId.ToString()), ("username", "doc"), ("role", "Doctor") })
        {
            var value = Encoding.UTF8.GetBytes(text);
            session.Setup(s => s.TryGetValue(key, out value!)).Returns(true);
        }

        return new LabController(factory.Object)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { Session = session.Object } }
        };
    }

    private static EncounterResponse Encounter(bool isClosed) => new(
        Guid.NewGuid(), Guid.NewGuid(), "Pat Ient", "MRN-1", null, DoctorId, "doc", "Outpatient",
        DateTime.UtcNow, null, null, null, null, null, null, null, isClosed, DateTime.UtcNow, null, [], []);

    /// <summary>Answers 403 for anything without a configured response, as the API does for a missing role.</summary>
    private sealed class FakeApi : HttpMessageHandler
    {
        public Dictionary<string, object> Responses { get; } = [];
        public CreateLabOrderRequest? Posted { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (!Responses.TryGetValue(request.RequestUri!.PathAndQuery, out var body))
                return new HttpResponseMessage(HttpStatusCode.Forbidden);
            if (request.Method == HttpMethod.Post)
                Posted = await request.Content!.ReadFromJsonAsync<CreateLabOrderRequest>(cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(body, body.GetType()) };
        }
    }
}
