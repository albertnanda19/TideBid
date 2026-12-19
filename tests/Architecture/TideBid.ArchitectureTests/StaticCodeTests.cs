using System.Diagnostics.CodeAnalysis;
using Shouldly;

namespace TideBid.ArchitectureTests;

[SuppressMessage("Naming", "CA1707:Identifiers should not contain underscores", Justification = "Test names follow the Method_State_Expected convention required by the project testing rules.")]
[Trait("Category", "Architecture")]
[Trait("Rule", "StaticCode")]
public sealed class StaticCodeTests
{
    private static readonly string[] _bannedAssemblyNamePrefixes = ["MediatR", "AutoMapper", "MassTransit", "FluentAssertions"];

    [Fact]
    public void ProductionAssemblies_WhenReferencesAreInspected_ThenNoBannedPackageIsReferenced()
    {
        var assemblies = ProductionCatalog.LoadAllAssemblies();
        assemblies.Count.ShouldBe(ProductionCatalog.AssemblyNames.Count);
        var violations = new List<string>();
        int scannedReferences = 0;
        foreach (var assembly in assemblies)
        {
            foreach (var reference in assembly.GetReferencedAssemblies())
            {
                scannedReferences++;
                string referenceName = reference.Name ?? string.Empty;
                foreach (string banned in _bannedAssemblyNamePrefixes)
                {
                    if (referenceName.StartsWith(banned, StringComparison.Ordinal))
                    {
                        violations.Add($"{assembly.GetName().Name} references banned assembly {referenceName}");
                    }
                }
            }
        }

        scannedReferences.ShouldBeGreaterThan(0);
        violations.ShouldBeEmpty(string.Join(Environment.NewLine, violations));
    }

    [Fact]
    public void ProductionMethods_WhenBodiesAreScanned_ThenNoMethodCallsDateTimeNowOrUtcNow()
    {
        var assemblies = ProductionCatalog.LoadAllAssemblies();
        var (violations, scannedMethods) = ForbiddenMemberScanner.FindForbiddenDateTimeCalls(assemblies);

        scannedMethods.ShouldBeGreaterThan(0);
        violations.ShouldBeEmpty(string.Join(Environment.NewLine, violations));
    }

    [Fact]
    public void ProductionMethods_WhenSignaturesAreScanned_ThenNoMethodIsAsyncVoid()
    {
        var assemblies = ProductionCatalog.LoadAllAssemblies();
        var (violations, scannedMethods) = ForbiddenMemberScanner.FindAsyncVoidMethods(assemblies);

        scannedMethods.ShouldBeGreaterThan(0);
        violations.ShouldBeEmpty(string.Join(Environment.NewLine, violations));
    }
}
