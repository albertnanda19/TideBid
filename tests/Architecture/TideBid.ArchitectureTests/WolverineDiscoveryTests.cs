using System.Collections;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using Shouldly;
using Wolverine;

namespace TideBid.ArchitectureTests;

[SuppressMessage("Naming", "CA1707:Identifiers should not contain underscores", Justification = "Test names follow the Method_State_Expected convention required by the project testing rules.")]
[SuppressMessage("Globalization", "CA2000:Dispose objects before losing scope", Justification = "WolverineOptions is not disposable; the analyzer conservatively flags its creation in this reflection-only guard.")]
[Trait("Category", "Architecture")]
[Trait("Requirement", "FR-03")]
public sealed class WolverineDiscoveryTests
{
    [Fact]
    public void ProductionModules_WithHandlers_RegisterApplicationAssemblyWithWolverineDiscovery()
    {
        var guardedModules = new List<string>();
        foreach (string module in ProductionCatalog.ModuleNames)
        {
            var applicationAssembly = ProductionCatalog.LoadAssembly(ProductionCatalog.ModuleAssemblyName(module, "Application"));
            if (!ContainsHandler(applicationAssembly))
            {
                continue;
            }

            guardedModules.Add(module);
            var infrastructureAssembly = ProductionCatalog.LoadAssembly(ProductionCatalog.ModuleAssemblyName(module, "Infrastructure"));
            var extensionType = GetWolverineExtensionType(infrastructureAssembly);
            extensionType.ShouldNotBeNull(
                $"Module {module} has Wolverine handlers in {applicationAssembly.GetName().Name} but {infrastructureAssembly.GetName().Name} does not declare [assembly: WolverineModule<T>] with an IWolverineExtension that includes the application assembly.");
            typeof(IWolverineExtension).IsAssignableFrom(extensionType).ShouldBeTrue(
                $"Module {module} Wolverine extension {extensionType.FullName} must implement IWolverineExtension.");

            var options = new WolverineOptions();
            ((IWolverineExtension)Activator.CreateInstance(extensionType)!).Configure(options);

            DiscoveryContainsAssembly(options, applicationAssembly).ShouldBeTrue(
                $"Module {module} Wolverine extension {extensionType.FullName} must call Discovery.IncludeAssembly for {applicationAssembly.GetName().Name}.");
        }

        guardedModules.Count.ShouldBeGreaterThanOrEqualTo(2, "Guard must actually check the modules that contain handlers (Landing and Auction today).");
    }

    private static bool ContainsHandler(Assembly assembly)
    {
        return assembly.GetTypes().Any(type =>
            type.IsAbstract
            && type.IsSealed
            && type.GetMethods(BindingFlags.Public | BindingFlags.Static)
                .Any(method => method.Name.StartsWith("Handle", StringComparison.Ordinal)));
    }

    private static Type? GetWolverineExtensionType(Assembly infrastructureAssembly)
    {
        foreach (var attribute in infrastructureAssembly.GetCustomAttributesData())
        {
            var attributeType = attribute.AttributeType;
            if (!attributeType.Name.StartsWith("WolverineModuleAttribute", StringComparison.Ordinal))
            {
                continue;
            }

            return attributeType.IsGenericType ? attributeType.GetGenericArguments()[0] : null;
        }

        return null;
    }

    private static bool DiscoveryContainsAssembly(WolverineOptions options, Assembly applicationAssembly)
    {
        var assemblies = new HashSet<Assembly>();
        CollectAssemblies(options.Discovery, assemblies, new HashSet<object>(ReferenceEqualityComparer.Instance), 0);
        return assemblies.Contains(applicationAssembly);
    }

    private static void CollectAssemblies(object? current, HashSet<Assembly> assemblies, HashSet<object> visited, int depth)
    {
        if (current is null || depth > 3)
        {
            return;
        }

        if (current is Assembly assembly)
        {
            assemblies.Add(assembly);
            return;
        }

        if (current is Type || current is string || current.GetType().IsPrimitive)
        {
            return;
        }

        if (!visited.Add(current))
        {
            return;
        }

        if (current is IEnumerable enumerable)
        {
            foreach (object? item in enumerable)
            {
                CollectAssemblies(item, assemblies, visited, depth + 1);
            }

            return;
        }

        var type = current.GetType();
        if (type.FullName?.StartsWith("Wolverine", StringComparison.Ordinal) != true)
        {
            return;
        }

        foreach (var field in type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
        {
            CollectAssemblies(field.GetValue(current), assemblies, visited, depth + 1);
        }

        foreach (var property in type.GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
        {
            if (property.GetIndexParameters().Length > 0 || property.GetMethod?.IsStatic == true)
            {
                continue;
            }

            try
            {
                CollectAssemblies(property.GetValue(current), assemblies, visited, depth + 1);
            } catch (TargetInvocationException)
            {
            }
        }
    }
}
