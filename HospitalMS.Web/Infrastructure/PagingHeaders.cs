using System.Globalization;
using HospitalMS.Business.Models;
using Microsoft.AspNetCore.Http.Extensions;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.Web.Infrastructure;

/// <summary>
/// REST list endpoints return one page: the body is still the JSON array of items, and the
/// paging details travel in headers (<c>X-Total-Count</c>, <c>X-Page</c>, <c>X-Page-Size</c>,
/// <c>X-Total-Pages</c>, and an RFC 8288 <c>Link</c> header with first/prev/next/last).
/// </summary>
public static class PagingHeaders
{
    public const int ApiDefaultPageSize = 50;

    public static readonly string[] Names = ["X-Total-Count", "X-Page", "X-Page-Size", "X-Total-Pages", "Link"];

    /// <summary>API paging: <paramref name="pageSize"/> defaults to <see cref="ApiDefaultPageSize"/>, at most 200.</summary>
    public static PageRequest ApiPage(int? page, int? pageSize) => new(page, pageSize ?? ApiDefaultPageSize);

    public static OkObjectResult OkPaged<T>(this ControllerBase controller, PagedResult<T> result)
    {
        var response = controller.Response;
        var invariant = CultureInfo.InvariantCulture;
        response.Headers["X-Total-Count"] = result.TotalCount.ToString(invariant);
        response.Headers["X-Page"] = result.Page.ToString(invariant);
        response.Headers["X-Page-Size"] = result.PageSize.ToString(invariant);
        response.Headers["X-Total-Pages"] = result.TotalPages.ToString(invariant);

        var links = new List<string> { Link(controller.Request, 1, result.PageSize, "first") };
        if (result.HasPrevious) links.Add(Link(controller.Request, result.Page - 1, result.PageSize, "prev"));
        if (result.HasNext) links.Add(Link(controller.Request, result.Page + 1, result.PageSize, "next"));
        links.Add(Link(controller.Request, result.TotalPages, result.PageSize, "last"));
        response.Headers["Link"] = string.Join(", ", links);

        return controller.Ok(result.Items);
    }

    private static string Link(HttpRequest request, int page, int pageSize, string rel)
    {
        var query = request.Query
            .Where(q => !q.Key.Equals("page", StringComparison.OrdinalIgnoreCase)
                        && !q.Key.Equals("pageSize", StringComparison.OrdinalIgnoreCase))
            .SelectMany(q => q.Value.Select(v => new KeyValuePair<string, string?>(q.Key, v)))
            .Append(new("page", page.ToString(CultureInfo.InvariantCulture)))
            .Append(new("pageSize", pageSize.ToString(CultureInfo.InvariantCulture)));
        var url = $"{request.PathBase}{request.Path}{QueryString.Create(query)}";
        return $"<{url}>; rel=\"{rel}\"";
    }
}
