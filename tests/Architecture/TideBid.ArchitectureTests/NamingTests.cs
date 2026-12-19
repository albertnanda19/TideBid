using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.CompilerServices;
using Shouldly;

namespace TideBid.ArchitectureTests;

[SuppressMessage("Naming", "CA1707:Identifiers should not contain underscores", Justification = "Test names follow the Method_State_Expected convention required by the project testing rules.")]
[Trait("Category", "Architecture")]
[Trait("Rule", "Naming")]
public sealed class NamingTests
{
    private static readonly string[] _bannedTypeNameWords = ["Manager", "Helper", "Util", "Processor", "Data", "Info", "Temp", "Obj"];

    [Fact]
    public void ProductionTypes_WhenNamesAreInspected_ThenNoTypeNameEndsWithBannedWord()
    {
        var types = GetProductionTypes();
        types.Length.ShouldBeGreaterThan(0);
        var violations = new List<string>();
        foreach (var type in types)
        {
            string name = StripGenericArity(type.Name);
            foreach (string banned in _bannedTypeNameWords)
            {
                if (string.Equals(name, banned, StringComparison.Ordinal)
                    || name.EndsWith(banned, StringComparison.Ordinal))
                {
                    violations.Add($"{type.FullName} ends with banned word {banned}");
                }
            }
        }

        violations.ShouldBeEmpty(string.Join(Environment.NewLine, violations));
    }

    [Fact]
    public void ProductionTypes_WhenNameEndsWithQuery_ThenNameStartsWithGet()
    {
        var types = GetProductionTypes();
        types.Length.ShouldBeGreaterThan(0);
        var violations = new List<string>();
        foreach (var type in types)
        {
            string name = StripGenericArity(type.Name);
            if (name.EndsWith("Query", StringComparison.Ordinal)
                && !name.StartsWith("Get", StringComparison.Ordinal))
            {
                violations.Add($"{type.FullName} ends with Query but does not start with Get");
            }
        }

        violations.ShouldBeEmpty(string.Join(Environment.NewLine, violations));
    }

    private static Type[] GetProductionTypes()
    {
        return ProductionCatalog.LoadAllAssemblies()
            .SelectMany(a => a.GetTypes())
            .Where(t => t.GetCustomAttribute<CompilerGeneratedAttribute>() is null
                && !t.Name.StartsWith('<'))
            .ToArray();
    }

    private static string StripGenericArity(string name)
    {
        int tick = name.IndexOf('`', StringComparison.Ordinal);
        return tick >= 0 ? name[..tick] : name;
    }
}
