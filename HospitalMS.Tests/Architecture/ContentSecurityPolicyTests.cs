using System.Text.RegularExpressions;

namespace HospitalMS.Tests.Architecture;

/// <summary>
/// The Content-Security-Policy makes browsers silently ignore inline scripts, style blocks and
/// on* attributes, so a view that uses them compiles but does not work.
/// </summary>
public sealed partial class ContentSecurityPolicyTests
{
    [GeneratedRegex("""<script(?![^>]*\bsrc=)[^>]*>|<style\b|\son[a-z]+\s*=\s*["']""", RegexOptions.IgnoreCase)]
    private static partial Regex BlockedMarkup();

    [Fact]
    public void Views_ContainNoMarkupBlockedByTheContentSecurityPolicy()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "HospitalManagementSystem.sln")))
            root = root.Parent;
        Assert.NotNull(root);

        var views = Directory.GetFiles(Path.Combine(root.FullName, "HospitalMS.Web", "Views"), "*.cshtml", SearchOption.AllDirectories);
        Assert.NotEmpty(views);

        var blocked = views.SelectMany(path => BlockedMarkup().Matches(File.ReadAllText(path))
            .Select(match => $"{Path.GetRelativePath(root.FullName, path)}: {match.Value.Trim()}"));
        Assert.Empty(blocked);
    }
}
