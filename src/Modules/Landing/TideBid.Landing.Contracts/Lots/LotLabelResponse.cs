using System.Diagnostics.CodeAnalysis;

namespace TideBid.Landing.Contracts.Lots;

[SuppressMessage("Performance", "CA1819:Properties should not return arrays", Justification = "The PDF file bytes are the contract payload handed directly to the HTTP file result.")]
public sealed record LotLabelResponse(
    byte[] Content,
    string ContentType,
    string FileName);
