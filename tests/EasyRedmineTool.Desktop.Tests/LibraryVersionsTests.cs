namespace EasyRedmineTool.Desktop.Tests;

using EasyRedmineTool.Desktop;

using System.Xml.Linq;

public sealed class LibraryVersionsTests
{
    [Fact]
    public void Shown_versions_are_those_of_the_referenced_packages()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(root!.FullName, "Directory.Packages.props"))) root = root.Parent;
        var referenced = XDocument.Load(Path.Combine(root.FullName, "Directory.Packages.props"))
            .Descendants("PackageVersion")
            .ToDictionary(item => item.Attribute("Include")!.Value, item => item.Attribute("Version")!.Value);

        Assert.NotEmpty(LibraryVersions.All);
        Assert.All(LibraryVersions.All, library => Assert.Equal(referenced[library.Name], library.Version));
    }
}
