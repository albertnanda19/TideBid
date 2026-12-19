using System.ComponentModel.DataAnnotations;
using System.Diagnostics.CodeAnalysis;

namespace TideBid.AuctionEngine;

[SuppressMessage("Performance", "CA1812", Justification = "Instantiated by configuration binding and the options factory via reflection.")]
internal sealed class AuctionEngineOptions
{
    public const string SectionName = "AuctionEngine";

    private const int DefaultSiloPort = 11_111;
    private const int DefaultGatewayPort = 30_000;

    [Required]
    public string ClusterId { get; set; } = string.Empty;

    [Required]
    public string ServiceId { get; set; } = string.Empty;

    [Range(1, 65_535)]
    public int SiloPort { get; set; } = DefaultSiloPort;

    [Range(1, 65_535)]
    public int GatewayPort { get; set; } = DefaultGatewayPort;

    [Required]
    public string StorageProviderName { get; set; } = "auction-storage";
}
