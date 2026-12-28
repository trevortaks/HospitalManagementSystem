using System.Text.RegularExpressions;

namespace HospitalMS.Tests.Architecture;

/// <summary>The web app refuses posts without an antiforgery token, so every POST form must contain one.</summary>
public sealed partial class AntiforgeryTests
{
    [GeneratedRegex("""(?<tag><form\b(?:"[^"]*"|[^>"])*>)(?<body>.*?)</form>""", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex Form();

    [GeneratedRegex("""\smethod\s*=\s*["']?post""", RegexOptions.IgnoreCase)]
    private static partial Regex Post();

    // The form tag helper adds the token itself, unless the form has a plain action attribute or opts out.
    [GeneratedRegex("""\saction\s*=|asp-antiforgery\s*=\s*["']false""", RegexOptions.IgnoreCase)]
    private static partial Regex NoAutomaticToken();

    [Fact]
    public void EveryPostForm_ContainsAToken()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "HospitalManagementSystem.sln")))
            root = root.Parent;
        Assert.NotNull(root);

        var posts = Directory.GetFiles(Path.Combine(root.FullName, "HospitalMS.Web", "Views"), "*.cshtml", SearchOption.AllDirectories)
            .SelectMany(path => Form().Matches(File.ReadAllText(path)).Select(form => (path, form)))
            .Where(f => Post().IsMatch(f.form.Groups["tag"].Value))
            .ToArray();
        Assert.NotEmpty(posts);

        Assert.Empty(posts
            .Where(f => NoAutomaticToken().IsMatch(f.form.Groups["tag"].Value) && !f.form.Groups["body"].Value.Contains("AntiForgeryToken"))
            .Select(f => $"{Path.GetFileName(f.path)}: {f.form.Groups["tag"].Value}"));
    }
}
