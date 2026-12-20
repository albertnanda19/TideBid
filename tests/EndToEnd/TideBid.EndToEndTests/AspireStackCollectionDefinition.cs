using System.Diagnostics.CodeAnalysis;

namespace TideBid.EndToEndTests;

[SuppressMessage("Performance", "CA1515:Consider making public types internal", Justification = "xUnit discovers collection definitions by reflection, so the type must be public.")]
[CollectionDefinition(CollectionName)]
public sealed class AspireStackCollectionDefinition : ICollectionFixture<AspireStackFixture>
{
    public const string CollectionName = "AspireStack";
}
