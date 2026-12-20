using Shouldly;

namespace TideBid.UnitTests.Web;

[Trait("Category", "Web")]
public sealed class AuthNavigationMarkupTests
{
    [Fact]
    public void MainLayout_LoginControl_DisablesEnhancedNavigation()
    {
        string line = ReadSingleLine("src/TideBid.Web/Components/Layout/MainLayout.razor", "/auth/login");

        line.ShouldContain("data-enhance-nav=\"false\"");
    }

    [Fact]
    public void MainLayout_LogoutForm_DisablesEnhancedNavigation()
    {
        string line = ReadSingleLine("src/TideBid.Web/Components/Layout/MainLayout.razor", "/auth/logout");

        line.ShouldContain("data-enhance-nav=\"false\"");
    }

    [Fact]
    public void Routes_LoginAnchor_DisablesEnhancedNavigation()
    {
        string line = ReadSingleLine("src/TideBid.Web/Components/Routes.razor", "/auth/login");

        line.ShouldContain("data-enhance-nav=\"false\"");
    }

    private static string ReadSingleLine(string relativePath, string marker)
    {
        string path = Path.Combine(FindRepositoryRoot(), relativePath);
        string[] lines = File.ReadAllLines(path);

        return lines.Single(line => line.Contains(marker, StringComparison.Ordinal));
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "TideBid.slnx")))
        {
            directory = directory.Parent;
        }

        directory.ShouldNotBeNull("Repository root containing TideBid.slnx must be found from the test output directory.");

        return directory.FullName;
    }
}
