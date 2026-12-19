using System.Diagnostics.CodeAnalysis;
using Shouldly;

namespace TideBid.ArchitectureTests;

[SuppressMessage("Naming", "CA1707:Identifiers should not contain underscores", Justification = "Test names follow the Method_State_Expected convention required by the project testing rules.")]
[Trait("Category", "Architecture")]
[Trait("Rule", "ModuleIsolation")]
public sealed class ModuleIsolationTests
{
    [Fact]
    public void ModuleAssemblies_WhenInspected_ThenNoneDependsOnAnotherModuleInternalLayers()
    {
        var violations = new List<string>();
        foreach (string module in ProductionCatalog.ModuleNames)
        {
            foreach (string layer in ProductionCatalog.LayerNames)
            {
                var assembly = ProductionCatalog.LoadAssembly(ProductionCatalog.ModuleAssemblyName(module, layer));
                violations.AddRange(DependencyChecks.FindViolations(assembly, ProductionCatalog.CrossModuleForbiddenNamespaces(module, layer)));
            }
        }

        violations.ShouldBeEmpty(string.Join(Environment.NewLine, violations));
    }
}
