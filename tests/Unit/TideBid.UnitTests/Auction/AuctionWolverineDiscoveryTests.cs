using System.Diagnostics.CodeAnalysis;
using Marten;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using Shouldly;
using TideBid.Auction.Contracts.Sessions;
using TideBid.Auction.Domain.Sessions;
using TideBid.Auction.Infrastructure;
using TideBid.BuildingBlocks.Results;
using Wolverine;

namespace TideBid.UnitTests.Auction;

[SuppressMessage("Naming", "CA1707:Identifiers should not contain underscores", Justification = "Test names follow the Method_State_Expected convention required by the project testing rules.")]
[Trait("Category", "Auction")]
[Trait("Requirement", "FR-03")]
public sealed class AuctionWolverineDiscoveryTests
{
    private static readonly DateTimeOffset _now = new(2026, 1, 2, 4, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task InvokeAsync_WithProductionAuctionRegistration_FormsHandlersWithoutServiceLocation()
    {
        using var host = Host.CreateDefaultBuilder()
            .UseEnvironment("Development")
            .ConfigureServices(services =>
            {
                services.AddSingleton<TimeProvider>(new FakeTimeProvider(_now));
                services.AddSingleton<IDocumentSession>(_ => Substitute.For<IDocumentSession>());
                services.AddSingleton<IDocumentOperations>(_ => Substitute.For<IDocumentOperations>());
                services.AddAuctionModule(new ConfigurationBuilder().Build());
            })
            .UseWolverine(options =>
            {
            })
            .Build();
        await host.StartAsync(TestContext.Current.CancellationToken);
        try
        {
            using var scope = host.Services.CreateScope();
            var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();

            var compose = await bus.InvokeAsync<Result<AuctionSessionResponse>>(
                new ComposeAuctionSessionCommand([], 0, null), TestContext.Current.CancellationToken);
            compose.IsFailure.ShouldBeTrue();
            compose.Errors.Select(error => error.Code).ShouldContain(AuctionSessionErrorCodes.ComposedByRequired);
            compose.Errors.Select(error => error.Code).ShouldContain(AuctionSessionErrorCodes.TickIntervalTooSmall);
            compose.Errors.Select(error => error.Code).ShouldContain(AuctionSessionErrorCodes.LotsRequired);

            var get = await bus.InvokeAsync<Result<AuctionSessionResponse>>(
                new GetAuctionSessionQuery(Guid.Empty), TestContext.Current.CancellationToken);
            get.IsFailure.ShouldBeTrue();
            get.Errors[0].Code.ShouldBe(AuctionSessionErrorCodes.IdRequired);

            var cancel = await bus.InvokeAsync<Result<AuctionSessionResponse>>(
                new CancelAuctionSessionCommand(Guid.Empty, "auctioneer-1"), TestContext.Current.CancellationToken);
            cancel.IsFailure.ShouldBeTrue();
            cancel.Errors[0].Code.ShouldBe(AuctionSessionErrorCodes.IdRequired);
        } finally
        {
            await host.StopAsync(TestContext.Current.CancellationToken);
        }
    }
}
