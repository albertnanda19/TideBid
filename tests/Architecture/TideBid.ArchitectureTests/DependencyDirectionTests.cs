using System.Diagnostics.CodeAnalysis;
using Shouldly;

namespace TideBid.ArchitectureTests;

[SuppressMessage("Naming", "CA1707:Identifiers should not contain underscores", Justification = "Test names follow the Method_State_Expected convention required by the project testing rules.")]
[Trait("Category", "Architecture")]
[Trait("Rule", "DependencyDirection")]
public sealed class DependencyDirectionTests
{
    [Fact]
    public void DomainAssemblies_WhenInspected_ThenTheyOnlyDependOnBuildingBlocks()
    {
        var violations = new List<string>();
        foreach (string module in ProductionCatalog.ModuleNames)
        {
            var assembly = ProductionCatalog.LoadAssembly(ProductionCatalog.ModuleAssemblyName(module, "Domain"));
            violations.AddRange(DependencyChecks.FindViolations(assembly, ProductionCatalog.DomainForbiddenNamespaces(module)));
        }

        violations.ShouldBeEmpty(string.Join(Environment.NewLine, violations));
    }

    [Fact]
    public void ContractsAssemblies_WhenInspected_ThenTheyOnlyDependOnBuildingBlocksContracts()
    {
        var violations = new List<string>();
        foreach (string module in ProductionCatalog.ModuleNames)
        {
            var assembly = ProductionCatalog.LoadAssembly(ProductionCatalog.ModuleAssemblyName(module, "Contracts"));
            violations.AddRange(DependencyChecks.FindViolations(assembly, ProductionCatalog.ContractsForbiddenNamespaces(module)));
        }

        violations.ShouldBeEmpty(string.Join(Environment.NewLine, violations));
    }

    [Fact]
    public void ApplicationAssemblies_WhenInspected_ThenTheyDoNotDependOnInfrastructure()
    {
        var violations = new List<string>();
        foreach (string module in ProductionCatalog.ModuleNames)
        {
            var assembly = ProductionCatalog.LoadAssembly(ProductionCatalog.ModuleAssemblyName(module, "Application"));
            violations.AddRange(DependencyChecks.FindViolations(assembly, ProductionCatalog.ApplicationForbiddenNamespaces(module)));
        }

        violations.ShouldBeEmpty(string.Join(Environment.NewLine, violations));
    }

    [Fact]
    public void InfrastructureAssemblies_WhenInspected_ThenTheyOnlyDependOnOwnApplicationAndDomain()
    {
        var violations = new List<string>();
        foreach (string module in ProductionCatalog.ModuleNames)
        {
            var assembly = ProductionCatalog.LoadAssembly(ProductionCatalog.ModuleAssemblyName(module, "Infrastructure"));
            violations.AddRange(DependencyChecks.FindViolations(assembly, ProductionCatalog.InfrastructureForbiddenNamespaces(module)));
        }

        violations.ShouldBeEmpty(string.Join(Environment.NewLine, violations));
    }

    [Fact]
    public void ApiAssembly_WhenInspected_ThenItDoesNotDependOnModuleDomainOrApplication()
    {
        var assembly = ProductionCatalog.LoadAssembly("TideBid.Api");
        var violations = DependencyChecks.FindViolations(assembly, ProductionCatalog.ApiForbiddenNamespaces());

        violations.ShouldBeEmpty(string.Join(Environment.NewLine, violations));
    }
}
