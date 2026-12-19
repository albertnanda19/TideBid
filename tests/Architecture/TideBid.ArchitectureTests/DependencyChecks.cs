using System.Reflection;
using NetArchTest.Rules;

namespace TideBid.ArchitectureTests;

internal static class DependencyChecks
{
    internal static IReadOnlyList<string> FindViolations(Assembly assembly, IReadOnlyList<string> forbiddenNamespaces)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        ArgumentNullException.ThrowIfNull(forbiddenNamespaces);
        var violations = new List<string>();
        foreach (string forbidden in forbiddenNamespaces)
        {
            var result = Types.InAssembly(assembly)
                .ShouldNot()
                .HaveDependencyOn(forbidden)
                .GetResult();
            if (result.IsSuccessful)
            {
                continue;
            }

            foreach (var failingType in result.FailingTypes)
            {
                string typeName = failingType.FullName ?? failingType.Name;
                violations.Add($"{typeName} must not depend on {forbidden}");
            }
        }

        return violations;
    }
}
