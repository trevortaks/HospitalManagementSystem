using HospitalMS.Common.Text;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;

namespace HospitalMS.Web.Infrastructure;

/// <summary>
/// Gives form fields without a [Display] name a readable one ("MedicalRecordNumber" →
/// "Medical record number"), used by labels and by validation messages such as
/// "The Medical record number field is required."
/// </summary>
public sealed class HumanizedDisplayNames : IDisplayMetadataProvider
{
    public void CreateDisplayMetadata(DisplayMetadataProviderContext context)
    {
        if (context.Key.MetadataKind != Microsoft.AspNetCore.Mvc.ModelBinding.Metadata.ModelMetadataKind.Property
            && context.Key.MetadataKind != Microsoft.AspNetCore.Mvc.ModelBinding.Metadata.ModelMetadataKind.Parameter)
        {
            return;
        }

        var name = context.Key.Name;
        if (context.DisplayMetadata.DisplayName is null && !string.IsNullOrEmpty(name))
        {
            var display = NameFormatting.Humanize(name);
            context.DisplayMetadata.DisplayName = () => display;
        }
    }
}
