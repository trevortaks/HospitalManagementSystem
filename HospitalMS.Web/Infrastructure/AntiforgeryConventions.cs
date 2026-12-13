using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApplicationModels;

namespace HospitalMS.Web.Infrastructure;

/// <summary>
/// Pages authenticate with a cookie, so their unsafe requests (POST, PUT, PATCH, DELETE)
/// must carry an antiforgery token. API controllers ([ApiController]) authenticate with a
/// bearer token that a browser never attaches on its own, so they are not exposed to CSRF
/// and are exempted: non-browser clients have no antiforgery cookie to send.
/// </summary>
public sealed class ExemptApiControllersFromAntiforgery : IControllerModelConvention
{
    public void Apply(ControllerModel controller)
    {
        var isApi = controller.Attributes.OfType<ApiControllerAttribute>().Any();
        if (isApi)
        {
            controller.Filters.Add(new IgnoreAntiforgeryTokenAttribute());
        }
    }
}
