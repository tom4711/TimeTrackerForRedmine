namespace EasyRedmineTool.Tests;

using System.Text.RegularExpressions;

/// <summary>
/// API, services, models and rules do not know who shows their results or in which language. They may return a
/// <c>LocalizedMessage</c> (catalog key plus values), which the view models render.
/// </summary>
public partial class LayerTests
{
    [Fact]
    public void Nothing_below_the_view_models_uses_them_or_the_active_language()
    {
        var core = Path.Combine(FindRepositoryRoot(), "src", "EasyRedmineTool.Core");
        string[] upper = ["ViewModels", "Localization", "DependencyInjection", "bin", "obj"];

        var violations = Directory.EnumerateFiles(core, "*.cs", SearchOption.AllDirectories)
            .Select(path => (Path: path, Relative: Path.GetRelativePath(core, path)))
            .Where(file => !upper.Contains(file.Relative.Split(Path.DirectorySeparatorChar)[0]))
            .SelectMany(file => File.ReadLines(file.Path)
                .Select((line, index) => (Line: line, Place: $"{file.Relative}:{index + 1}")))
            .Where(line => UpperLayer().IsMatch(line.Line))
            .Select(line => $"{line.Place} {line.Line.Trim()}");

        Assert.Empty(violations);
    }

    [Fact]
    public void Rows_do_not_know_the_page_that_shows_them()
    {
        var rows = Path.Combine(FindRepositoryRoot(), "src", "EasyRedmineTool.Core", "ViewModels");

        Assert.All(
            Directory.EnumerateFiles(rows, "*TimeEntryRowViewModel*.cs"),
            path => Assert.DoesNotContain("TimeEntriesViewModel", File.ReadAllText(path)));
    }

    [GeneratedRegex(@"\b(ViewModels|\w+ViewModel|UiText|UiLanguages|UiFormats)\b")]
    private static partial Regex UpperLayer();

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "EasyRedmineTool.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("Repository root not found.");
    }
}
