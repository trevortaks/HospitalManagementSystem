using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Razor.TagHelpers;

namespace HospitalMS.Web.TagHelpers;

/// <summary>
/// <c>asp-roles="Admin,Doctor"</c> renders the element only for those roles. This only hides
/// what a user cannot use; the RoleBasedAuth rules on the API are what enforce access.
/// </summary>
[HtmlTargetElement(Attributes = "asp-roles")]
public sealed class RolesTagHelper : TagHelper
{
    [HtmlAttributeName("asp-roles")]
    public string Roles { get; set; } = string.Empty;

    [ViewContext, HtmlAttributeNotBound]
    public ViewContext ViewContext { get; set; } = null!;

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        var role = ViewContext.HttpContext.Session.GetString("role");
        if (!Roles.Split(',', StringSplitOptions.TrimEntries).Contains(role))
            output.SuppressOutput();
    }
}
