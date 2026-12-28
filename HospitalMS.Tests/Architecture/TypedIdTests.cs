namespace HospitalMS.Tests.Architecture;

/// <summary>Staff pick records by name; no form may ask them to paste an internal id.</summary>
public sealed class TypedIdTests
{
    [Fact]
    public void Views_DoNotAskForIds()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "HospitalManagementSystem.sln")))
            root = root.Parent;
        Assert.NotNull(root);

        var views = Directory.GetFiles(Path.Combine(root.FullName, "HospitalMS.Web", "Views"), "*.cshtml", SearchOption.AllDirectories);
        Assert.NotEmpty(views);
        Assert.Empty(views.Where(path => File.ReadAllText(path).Contains("UUID")).Select(Path.GetFileName));
    }
}
