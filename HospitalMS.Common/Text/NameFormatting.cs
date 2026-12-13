using System.Text.RegularExpressions;

namespace HospitalMS.Common.Text;

public static partial class NameFormatting
{
    /// <summary>"MedicalRecordNumber" → "Medical record number".</summary>
    public static string Humanize(string name)
    {
        var spaced = WordBoundary().Replace(name, " ").Trim();
        return spaced.Length == 0 ? name : char.ToUpperInvariant(spaced[0]) + spaced[1..].ToLowerInvariant();
    }

    [GeneratedRegex(@"(?<=[a-z0-9])(?=[A-Z])|(?<=[A-Z])(?=[A-Z][a-z])")]
    private static partial Regex WordBoundary();
}
