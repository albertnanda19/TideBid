using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;
using Shouldly;

namespace TideBid.ArchitectureTests;

[SuppressMessage("Naming", "CA1707:Identifiers should not contain underscores", Justification = "Test names follow the Method_State_Expected convention required by the project testing rules.")]
[Trait("Category", "Architecture")]
[Trait("Rule", "SourceStructure")]
public sealed class SourceStructureTests
{
    private static readonly Regex _publicTypePattern = new(
        @"^\s*public\s+(?:(?:sealed|abstract|static|partial|readonly|unsafe|new)\s+)*(?:class|record|struct|interface|enum|delegate)\s+[A-Za-z_]",
        RegexOptions.Multiline | RegexOptions.CultureInvariant);

    [Fact]
    public void SourceFiles_WhenScanned_ThenNoFileDeclaresMoreThanOnePublicType()
    {
        string root = FindRepositoryRoot();
        root.Length.ShouldBeGreaterThan(0, "Repository root containing TideBid.slnx must be found from the test output directory.");
        string sourceDirectory = Path.Combine(root, "src");
        Directory.Exists(sourceDirectory).ShouldBeTrue($"Source directory {sourceDirectory} must exist.");

        string[] files = Directory
            .EnumerateFiles(sourceDirectory, "*.cs", SearchOption.AllDirectories)
            .Where(IsProductionSourceFile)
            .ToArray();
        files.Length.ShouldBeGreaterThanOrEqualTo(30);

        var violations = new List<string>();
        int filesWithOnePublicType = 0;
        foreach (string? file in files)
        {
            int count = _publicTypePattern.Count(File.ReadAllText(file));
            if (count == 1)
            {
                filesWithOnePublicType++;
            }

            if (count > 1)
            {
                violations.Add($"{file} declares {count} public types");
            }
        }

        filesWithOnePublicType.ShouldBeGreaterThanOrEqualTo(10);
        violations.ShouldBeEmpty(string.Join(Environment.NewLine, violations));
    }

    private static bool IsProductionSourceFile(string path)
    {
        string[] segments = path.Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries);
        return !segments.Any(s => string.Equals(s, "bin", StringComparison.Ordinal)
            || string.Equals(s, "obj", StringComparison.Ordinal));
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "TideBid.slnx")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        return string.Empty;
    }
}
