using System.Reflection;
using System.Text;
using Shouldly;

namespace TideBid.UnitTests.AuctionEngine;

[Trait("Category", "AuctionEngine")]
public sealed class OrleansProvisioningScriptTests
{
    private const string MainResourceName = "TideBid.AuctionEngine.Database.PostgreSQL-Main.sql";
    private const string ClusteringResourceName = "TideBid.AuctionEngine.Database.PostgreSQL-Clustering.sql";
    private const string PersistenceResourceName = "TideBid.AuctionEngine.Database.PostgreSQL-Persistence.sql";
    private const string ProvisionerTypeName = "TideBid.AuctionEngine.OrleansDatabaseProvisioner";
    private const string OptionsTypeName = "TideBid.AuctionEngine.AuctionEngineOptions";

    private static readonly (string ResourceName, string FileName)[] _expectedScripts =
    [
        (MainResourceName, "PostgreSQL-Main.sql"),
        (ClusteringResourceName, "PostgreSQL-Clustering.sql"),
        (PersistenceResourceName, "PostgreSQL-Persistence.sql"),
    ];

    private static readonly string[] _coreTables = ["OrleansQuery", "OrleansMembershipTable", "OrleansStorage"];

    [Fact]
    public void GetManifestResourceNames_WhenAuctionEngineAssemblyIsLoaded_ThenExactlyThreeExpectedScriptsAreEmbedded()
    {
        var assembly = LoadAuctionEngineAssembly();

        string[] embedded = assembly.GetManifestResourceNames()
            .Where(name => name.EndsWith(".sql", StringComparison.Ordinal))
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();
        string[] expected = _expectedScripts
            .Select(script => script.ResourceName)
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();

        embedded.Length.ShouldBe(3);
        string.Join("|", embedded).ShouldBe(string.Join("|", expected));
        foreach (string resourceName in embedded)
        {
            ReadEmbeddedBytes(assembly, resourceName).Length
                .ShouldBeGreaterThan(0, $"Embedded script '{resourceName}' must not be empty.");
        }
    }

    [Fact]
    public void EmbeddedScripts_WhenComparedToSourceFiles_ThenBytesAreIdentical()
    {
        var assembly = LoadAuctionEngineAssembly();
        string root = FindRepositoryRoot();
        root.Length.ShouldBeGreaterThan(
            0,
            "Repository root containing TideBid.slnx must be found from the test output directory.");

        foreach ((string resourceName, string fileName) in _expectedScripts)
        {
            string sourcePath = Path.Combine(root, "src", "TideBid.AuctionEngine", "Database", fileName);
            File.Exists(sourcePath).ShouldBeTrue($"Source script '{sourcePath}' must exist.");
            byte[] embeddedBytes = ReadEmbeddedBytes(assembly, resourceName);
            byte[] sourceBytes = File.ReadAllBytes(sourcePath);
            embeddedBytes.SequenceEqual(sourceBytes)
                .ShouldBeTrue($"Embedded resource '{resourceName}' differs from source file '{fileName}'.");
        }
    }

    [Fact]
    public void Scan_WhenScriptsAreCheckedForSqlComments_ThenNoCommentExistsOutsideLiterals()
    {
        var violations = new List<string>();
        foreach ((string _, string text) in ReadAllScripts(LoadAuctionEngineAssembly()))
        {
            var scan = SqlScriptScanner.Scan(text);
            violations.AddRange(scan.Comments);
        }

        violations.ShouldBeEmpty(string.Join(Environment.NewLine, violations));
    }

    [Fact]
    public void FindIdempotencyViolations_WhenScriptsAreScanned_ThenProvisioningStatementsAreIdempotent()
    {
        string combinedMaskedSql = GetCombinedMaskedSql(LoadAuctionEngineAssembly());

        var counts = SqlScriptScanner.CountStatements(combinedMaskedSql);
        counts.Tables.ShouldBeGreaterThan(0);
        counts.Indexes.ShouldBeGreaterThan(0);
        counts.Functions.ShouldBeGreaterThan(0);
        counts.QueryInserts.ShouldBeGreaterThan(0);

        var violations = SqlScriptScanner.FindIdempotencyViolations(combinedMaskedSql);
        violations.ShouldBeEmpty(string.Join(Environment.NewLine, violations));
    }

    [Fact]
    public void FindDestructiveViolations_WhenScriptsAreScanned_ThenNoTopLevelDestructiveStatementExists()
    {
        string combinedMaskedSql = GetCombinedMaskedSql(LoadAuctionEngineAssembly());

        var counts = SqlScriptScanner.CountStatements(combinedMaskedSql);
        counts.Tables.ShouldBeGreaterThan(0);

        var violations = SqlScriptScanner.FindDestructiveViolations(combinedMaskedSql);
        violations.ShouldBeEmpty(string.Join(Environment.NewLine, violations));
    }

    [Fact]
    public void GetProvisionerScriptOrder_WhenReflectedFromAssembly_ThenMainPrecedesClusteringAndPersistence()
    {
        var assembly = LoadAuctionEngineAssembly();

        string[] order = GetProvisionerScriptOrder(assembly);
        string[] expected = _expectedScripts.Select(script => script.ResourceName).ToArray();
        string.Join("|", order).ShouldBe(string.Join("|", expected));

        var maskedByResource = ReadMaskedScriptsByResource(assembly);
        maskedByResource[MainResourceName]
            .Contains("CREATE TABLE IF NOT EXISTS OrleansQuery", StringComparison.OrdinalIgnoreCase)
            .ShouldBeTrue("The first script must create OrleansQuery before later scripts insert into it.");
        maskedByResource[ClusteringResourceName]
            .Contains("INSERT INTO OrleansQuery", StringComparison.OrdinalIgnoreCase)
            .ShouldBeTrue("The clustering script must insert query rows into the table created by the main script.");
        maskedByResource[PersistenceResourceName]
            .Contains("INSERT INTO OrleansQuery", StringComparison.OrdinalIgnoreCase)
            .ShouldBeTrue("The persistence script must insert query rows into the table created by the main script.");
    }

    [Fact]
    public void GetCheckedCoreTables_WhenProvisionerIsReflected_ThenEveryCheckedTableIsCreatedByScripts()
    {
        var assembly = LoadAuctionEngineAssembly();

        string tablesSql = GetProvisionerCheckedTablesSql(assembly);
        foreach (string coreTable in _coreTables)
        {
            tablesSql.Contains($"'{coreTable}'", StringComparison.Ordinal)
                .ShouldBeTrue($"Provisioner must check core table '{coreTable}'.");
        }

        var maskedByResource = ReadMaskedScriptsByResource(assembly);
        (string ResourceName, string Table)[] creations =
        [
            (MainResourceName, "OrleansQuery"),
            (ClusteringResourceName, "OrleansMembershipTable"),
            (PersistenceResourceName, "OrleansStorage"),
        ];
        foreach ((string resourceName, string table) in creations)
        {
            maskedByResource[resourceName]
                .Contains($"CREATE TABLE IF NOT EXISTS {table}", StringComparison.OrdinalIgnoreCase)
                .ShouldBeTrue($"Script '{resourceName}' must create core table '{table}'.");
        }
    }

    [Fact]
    public void AuctionEngineOptions_WhenInspectedViaReflection_ThenTypeIsNotPublic()
    {
        var assembly = LoadAuctionEngineAssembly();

        var optionsType = assembly.GetType(OptionsTypeName, throwOnError: false)
            ?? throw new InvalidOperationException("AuctionEngineOptions must exist in the AuctionEngine assembly.");
        optionsType.IsPublic.ShouldBeFalse(
            "AuctionEngineOptions is internal, so its validation cannot be exercised without InternalsVisibleTo and no validation test is written for it.");
    }

    private static Assembly LoadAuctionEngineAssembly()
    {
        return Assembly.Load(new AssemblyName("TideBid.AuctionEngine"));
    }

    private static byte[] ReadEmbeddedBytes(Assembly assembly, string resourceName)
    {
        using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException(
                $"Embedded script '{resourceName}' is missing from the TideBid.AuctionEngine assembly.");
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        return memory.ToArray();
    }

    private static List<(string ResourceName, string Text)> ReadAllScripts(Assembly assembly)
    {
        var scripts = new List<(string ResourceName, string Text)>();
        foreach ((string resourceName, string _) in _expectedScripts)
        {
            string text = Encoding.UTF8.GetString(ReadEmbeddedBytes(assembly, resourceName));
            scripts.Add((resourceName, text));
        }

        return scripts;
    }

    private static string GetCombinedMaskedSql(Assembly assembly)
    {
        return string.Join(
            ";\n",
            ReadAllScripts(assembly).Select(script => SqlScriptScanner.Scan(script.Text).MaskedSql));
    }

    private static Dictionary<string, string> ReadMaskedScriptsByResource(Assembly assembly)
    {
        var maskedByResource = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach ((string resourceName, string text) in ReadAllScripts(assembly))
        {
            maskedByResource[resourceName] = SqlScriptScanner.Scan(text).MaskedSql;
        }

        return maskedByResource;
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

    private static Type GetProvisionerType(Assembly assembly)
    {
        return assembly.GetType(ProvisionerTypeName, throwOnError: false)
            ?? throw new InvalidOperationException(
                $"Provisioner type '{ProvisionerTypeName}' must exist in the TideBid.AuctionEngine assembly.");
    }

    private static IEnumerable<object?> GetStaticFieldValues(Type type)
    {
        foreach (var field in type.GetFields(
            BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
        {
            object? value = field.IsLiteral ? field.GetRawConstantValue() : field.GetValue(null);
            if (value is not null)
            {
                yield return value;
            }
        }
    }

    private static string[] GetProvisionerScriptOrder(Assembly assembly)
    {
        foreach (object? value in GetStaticFieldValues(GetProvisionerType(assembly)))
        {
            if (value is string[] scripts
                && scripts.Length == 3
                && scripts.All(script => script.EndsWith(".sql", StringComparison.Ordinal)))
            {
                return scripts;
            }
        }

        throw new InvalidOperationException(
            "The provisioner must expose its execution order as a static array of three script resource names.");
    }

    private static string GetProvisionerCheckedTablesSql(Assembly assembly)
    {
        foreach (object? value in GetStaticFieldValues(GetProvisionerType(assembly)))
        {
            if (value is string text && text.Contains("to_regclass", StringComparison.Ordinal))
            {
                return text;
            }
        }

        throw new InvalidOperationException(
            "The provisioner must expose its core-table check SQL containing to_regclass.");
    }
}
