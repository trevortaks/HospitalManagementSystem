using System.Text.RegularExpressions;

namespace HospitalMS.Tests.Architecture;

/// <summary>A view in the wrong folder compiles, then fails with a server error when its page is opened.</summary>
public sealed partial class ViewLocationTests
{
    [GeneratedRegex("""IActionResult>?\s+(?<action>\w+)\(|\bView\((?:"(?<name>\w+)")?""")]
    private static partial Regex ActionOrView();

    [Fact]
    public void EveryViewReturnedByAController_Exists()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "HospitalManagementSystem.sln")))
            root = root.Parent;
        Assert.NotNull(root);

        var web = Path.Combine(root.FullName, "HospitalMS.Web");
        var missing = new List<string>();
        var found = 0;
        foreach (var file in Directory.GetFiles(Path.Combine(web, "Controllers"), "*Controller.cs"))
        {
            var controller = Path.GetFileName(file)[..^"Controller.cs".Length];
            var action = string.Empty;
            foreach (Match match in ActionOrView().Matches(File.ReadAllText(file)))
            {
                if (match.Groups["action"].Success) { action = match.Groups["action"].Value; continue; }

                var view = match.Groups["name"].Success ? match.Groups["name"].Value : action;
                if (File.Exists(Path.Combine(web, "Views", controller, view + ".cshtml"))
                    || File.Exists(Path.Combine(web, "Views", "Shared", view + ".cshtml"))) found++;
                else missing.Add($"{controller}/{view}");
            }
        }

        Assert.NotEqual(0, found);
        Assert.Empty(missing);
    }
}
