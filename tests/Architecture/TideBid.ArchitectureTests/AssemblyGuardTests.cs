using System.Diagnostics.CodeAnalysis;
using Shouldly;

namespace TideBid.ArchitectureTests;

[SuppressMessage("Naming", "CA1707:Identifiers should not contain underscores", Justification = "Test names follow the Method_State_Expected convention required by the project testing rules.")]
[Trait("Category", "Architecture")]
[Trait("Rule", "AssemblyGuard")]
public sealed class AssemblyGuardTests
{
    [Fact]
    public void ProductionAssemblies_WhenLoaded_ThenEveryExpectedAssemblyIsRecognized()
    {
        var assemblies = ProductionCatalog.LoadAllAssemblies();

        assemblies.Count.ShouldBe(ProductionCatalog.AssemblyNames.Count);
        string[] loadedNames = assemblies.Select(a => a.GetName().Name ?? string.Empty).Order(StringComparer.Ordinal).ToArray();
        string[] expectedNames = ProductionCatalog.AssemblyNames.Order(StringComparer.Ordinal).ToArray();
        loadedNames.ShouldBe(expectedNames);

        foreach (var (assemblyName, markerType) in ProductionCatalog.MarkerTypeNames)
        {
            var assembly = ProductionCatalog.LoadAssembly(assemblyName);
            bool hasMarker = assembly.GetTypes().Any(t => string.Equals(t.FullName, markerType, StringComparison.Ordinal));
            hasMarker.ShouldBeTrue($"Assembly {assemblyName} must contain marker type {markerType}.");
        }

        foreach (string assemblyName in ProductionCatalog.NonEmptyAssemblyNames)
        {
            var assembly = ProductionCatalog.LoadAssembly(assemblyName);
            assembly.GetTypes().Length.ShouldBeGreaterThan(0, $"Assembly {assemblyName} must contain at least one type.");
        }
    }
}
