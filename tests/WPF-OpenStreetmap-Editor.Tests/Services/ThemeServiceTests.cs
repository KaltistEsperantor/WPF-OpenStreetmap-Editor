using System.Text.RegularExpressions;
using WPF_OpenStreetmap_Editor.Services;

namespace WPF_OpenStreetmap_Editor.Tests.Services;

public sealed class ThemeServiceTests {
    [Fact]
    public void WindowCodeBehindFiles_ApplyWindowTheme() {
        var sourceRoot = Path.Combine(GetRepositoryRoot(), "src", "WPF-OpenStreetmap-Editor");
        var windowFiles = Directory
            .EnumerateFiles(sourceRoot, "*.xaml.cs", SearchOption.AllDirectories)
            .Where(static path => Regex.IsMatch(
                File.ReadAllText(path),
                @"\bclass\s+\w+\s*:\s*Window\b"))
            .ToArray();

        Assert.NotEmpty(windowFiles);
        Assert.All(windowFiles, path => {
            var source = File.ReadAllText(path);
            Assert.Contains("ThemeService.ApplyWindowTheme(this);", source, StringComparison.Ordinal);
        });
    }

    private static string GetRepositoryRoot() {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null) {
            if (File.Exists(Path.Combine(directory.FullName, "WPF-OpenStreetmap-Editor.slnx"))) {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException("Could not find the repository root from the test output directory.");
    }
}
