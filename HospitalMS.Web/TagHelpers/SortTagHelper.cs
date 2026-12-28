using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Razor.TagHelpers;

namespace HospitalMS.Web.TagHelpers;

/// <summary>
/// <c>&lt;th sort-by="patient"&gt;</c> sorts a list by that column, and the other way round on the second click.
/// <c>sort-default="desc"</c> marks the column a list is sorted by when nobody chose one.
/// </summary>
[HtmlTargetElement("th", Attributes = "sort-by")]
public sealed class SortTagHelper : TagHelper
{
    [HtmlAttributeName("sort-by")]
    public string Key { get; set; } = string.Empty;

    [HtmlAttributeName("sort-default")]
    public string? Default { get; set; }

    [ViewContext, HtmlAttributeNotBound]
    public ViewContext ViewContext { get; set; } = null!;

    public override async Task ProcessAsync(TagHelperContext context, TagHelperOutput output)
    {
        var request = ViewContext.HttpContext.Request;
        var chosen = request.Query["sort"].ToString();
        var isCurrent = chosen.Length > 0 ? chosen == Key : Default is not null;
        var descending = chosen.Length > 0 ? request.Query["desc"] == "true" : Default == "desc";

        var link = new TagBuilder("a");
        link.AddCssClass("sort-link");
        link.Attributes["href"] = ViewHelpers.UrlWith(request, ("sort", Key), ("desc", isCurrent && !descending ? "true" : null), ("page", null));
        link.InnerHtml.AppendHtml(await output.GetChildContentAsync());
        if (isCurrent)
        {
            output.Attributes.SetAttribute("aria-sort", descending ? "descending" : "ascending");
            link.InnerHtml.AppendHtml($"<span class=\"sort-mark\" aria-hidden=\"true\">{(descending ? "▼" : "▲")}</span>");
        }
        output.Attributes.SetAttribute("scope", "col");
        output.Content.SetHtmlContent(link);
    }
}
