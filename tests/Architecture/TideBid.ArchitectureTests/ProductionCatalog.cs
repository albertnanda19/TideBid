using System.Reflection;

namespace TideBid.ArchitectureTests;

internal static class ProductionCatalog
{
    private static readonly string[] _modules = ["Landing", "Wallet", "Settlement", "Traceability", "Auction"];

    private static readonly string[] _layers = ["Domain", "Application", "Infrastructure", "Contracts"];

    private static readonly string[] _explicitAssemblyNames =
    [
        "TideBid.Api",
        "TideBid.AuctionEngine",
        "TideBid.AuctionEngine.Contracts",
        "TideBid.BuildingBlocks",
        "TideBid.BuildingBlocks.Contracts",
        "TideBid.ServiceDefaults",
    ];

    private static readonly Dictionary<string, string> _markers = new(StringComparer.Ordinal)
    {
        ["TideBid.BuildingBlocks"] = "TideBid.BuildingBlocks.Results.Result",
        ["TideBid.BuildingBlocks.Contracts"] = "TideBid.BuildingBlocks.Contracts.Events.IntegrationEvent",
        ["TideBid.ServiceDefaults"] = "TideBid.ServiceDefaults.HostDefaults",
        ["TideBid.Api"] = "Program",
        ["TideBid.Landing.Infrastructure"] = "TideBid.Landing.Infrastructure.LandingModuleExtensions",
        ["TideBid.Wallet.Infrastructure"] = "TideBid.Wallet.Infrastructure.WalletModuleExtensions",
        ["TideBid.Settlement.Infrastructure"] = "TideBid.Settlement.Infrastructure.SettlementModuleExtensions",
        ["TideBid.Traceability.Infrastructure"] = "TideBid.Traceability.Infrastructure.TraceabilityModuleExtensions",
        ["TideBid.Auction.Infrastructure"] = "TideBid.Auction.Infrastructure.AuctionModuleExtensions",
    };

    private static readonly string[] _assembliesWithTypes =
    [
        "TideBid.BuildingBlocks",
        "TideBid.BuildingBlocks.Contracts",
        "TideBid.ServiceDefaults",
        "TideBid.Api",
        "TideBid.AuctionEngine",
        "TideBid.Landing.Infrastructure",
        "TideBid.Wallet.Infrastructure",
        "TideBid.Settlement.Infrastructure",
        "TideBid.Traceability.Infrastructure",
        "TideBid.Auction.Domain",
        "TideBid.Auction.Contracts",
        "TideBid.Auction.Infrastructure",
    ];

    private static readonly string[] _allAssemblyNames = BuildAllAssemblyNames();

    internal static IReadOnlyList<string> ModuleNames => _modules;

    internal static IReadOnlyList<string> LayerNames => _layers;

    internal static IReadOnlyList<string> AssemblyNames => _allAssemblyNames;

    internal static IReadOnlyDictionary<string, string> MarkerTypeNames => _markers;

    internal static IReadOnlyList<string> NonEmptyAssemblyNames => _assembliesWithTypes;

    internal static Assembly LoadAssembly(string assemblyName)
    {
        ArgumentNullException.ThrowIfNull(assemblyName);
        return Assembly.Load(new AssemblyName(assemblyName));
    }

    internal static IReadOnlyList<Assembly> LoadAllAssemblies()
    {
        return _allAssemblyNames.Select(LoadAssembly).ToArray();
    }

    internal static string ModuleAssemblyName(string module, string layer)
    {
        ArgumentNullException.ThrowIfNull(module);
        ArgumentNullException.ThrowIfNull(layer);
        return $"TideBid.{module}.{layer}";
    }

    internal static IReadOnlyList<string> CrossModuleForbiddenNamespaces(string module, string currentLayer)
    {
        ArgumentNullException.ThrowIfNull(module);
        ArgumentNullException.ThrowIfNull(currentLayer);
        var forbidden = new List<string>();
        foreach (string other in _modules)
        {
            if (string.Equals(other, module, StringComparison.Ordinal))
            {
                continue;
            }

            foreach (string layer in _layers)
            {
                if (string.Equals(currentLayer, "Application", StringComparison.Ordinal)
                    && string.Equals(layer, "Contracts", StringComparison.Ordinal))
                {
                    continue;
                }

                forbidden.Add(ModuleAssemblyName(other, layer));
            }
        }

        return forbidden;
    }

    internal static IReadOnlyList<string> DomainForbiddenNamespaces(string module)
    {
        ArgumentNullException.ThrowIfNull(module);
        var forbidden = CrossModuleForbiddenNamespaces(module, "Domain").ToList();
        forbidden.Add(ModuleAssemblyName(module, "Application"));
        forbidden.Add(ModuleAssemblyName(module, "Infrastructure"));
        forbidden.Add(ModuleAssemblyName(module, "Contracts"));
        forbidden.Add("TideBid.Api");
        forbidden.Add("TideBid.AuctionEngine");
        forbidden.Add("TideBid.ServiceDefaults");
        forbidden.Add("TideBid.Web");
        forbidden.Add("TideBid.BuildingBlocks.Contracts");
        forbidden.Add("Marten");
        forbidden.Add("Microsoft.EntityFrameworkCore");
        forbidden.Add("Wolverine");
        forbidden.Add("Microsoft.AspNetCore");
        forbidden.Add("Microsoft.Orleans");
        forbidden.Add("Orleans");
        return forbidden;
    }

    internal static IReadOnlyList<string> ContractsForbiddenNamespaces(string module)
    {
        ArgumentNullException.ThrowIfNull(module);
        var forbidden = CrossModuleForbiddenNamespaces(module, "Contracts").ToList();
        foreach (string layer in _layers)
        {
            if (!string.Equals(layer, "Contracts", StringComparison.Ordinal))
            {
                forbidden.Add(ModuleAssemblyName(module, layer));
            }
        }

        forbidden.Add("TideBid.Api");
        forbidden.Add("TideBid.AuctionEngine");
        forbidden.Add("TideBid.ServiceDefaults");
        forbidden.Add("TideBid.Web");
        forbidden.Add("TideBid.BuildingBlocks.Domain");
        forbidden.Add("TideBid.BuildingBlocks.Results");
        forbidden.Add("TideBid.BuildingBlocks.StronglyTypedIds");
        return forbidden;
    }

    internal static IReadOnlyList<string> ApplicationForbiddenNamespaces(string module)
    {
        ArgumentNullException.ThrowIfNull(module);
        var forbidden = CrossModuleForbiddenNamespaces(module, "Application").ToList();
        forbidden.Add(ModuleAssemblyName(module, "Infrastructure"));
        forbidden.Add("TideBid.Api");
        forbidden.Add("TideBid.AuctionEngine");
        forbidden.Add("TideBid.ServiceDefaults");
        forbidden.Add("TideBid.Web");
        return forbidden;
    }

    internal static IReadOnlyList<string> InfrastructureForbiddenNamespaces(string module)
    {
        ArgumentNullException.ThrowIfNull(module);
        var forbidden = CrossModuleForbiddenNamespaces(module, "Infrastructure").ToList();
        forbidden.Add(ModuleAssemblyName(module, "Contracts"));
        forbidden.Add("TideBid.Api");
        forbidden.Add("TideBid.AuctionEngine");
        forbidden.Add("TideBid.ServiceDefaults");
        forbidden.Add("TideBid.Web");
        return forbidden;
    }

    internal static IReadOnlyList<string> ApiForbiddenNamespaces()
    {
        var forbidden = new List<string>();
        foreach (string module in _modules)
        {
            forbidden.Add(ModuleAssemblyName(module, "Domain"));
            forbidden.Add(ModuleAssemblyName(module, "Application"));
        }

        return forbidden;
    }

    private static string[] BuildAllAssemblyNames()
    {
        List<string> names = new(_explicitAssemblyNames);
        foreach (string module in _modules)
        {
            foreach (string layer in _layers)
            {
                names.Add(ModuleAssemblyName(module, layer));
            }
        }

        return names.ToArray();
    }
}
