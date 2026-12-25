using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using Marten;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;
using Shouldly;
using TideBid.Api.Errors;
using TideBid.Auction.Application.Sessions;
using TideBid.Auction.Contracts.Sessions;
using TideBid.Auction.Domain.Sessions;
using TideBid.Auction.Infrastructure;
using TideBid.BuildingBlocks.Results;
using TideBid.IntegrationTests.Messaging;
using TideBid.Landing.Application.Lots;
using TideBid.Landing.Contracts.Landings;
using TideBid.Landing.Contracts.Lots;
using TideBid.Landing.Infrastructure;
using TideBid.Landing.Infrastructure.Projections;
using Wolverine;
using Wolverine.ErrorHandling;
using Wolverine.Marten;

namespace TideBid.IntegrationTests.Auction;

[SuppressMessage("Naming", "CA1707:Identifiers should not contain underscores", Justification = "Test names follow the Method_State_Expected convention required by the project testing rules.")]
[SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "The tests intentionally capture transactional exceptions to assert that exactly one concurrent writer wins.")]
[Trait("Category", "Auction")]
[Trait("Requirement", "FR-03")]
public sealed class AuctionSessionPersistenceTests
{
    private const string ConnectionEnvironmentVariable = "TIDEBID_TEST_POSTGRESQL_CONNECTION";

    private static readonly TimeSpan[] _retryDelays =
    [
        TimeSpan.FromMilliseconds(100),
        TimeSpan.FromMilliseconds(500),
        TimeSpan.FromMilliseconds(2000)
    ];

    [Fact]
    public async Task Compose_PersistsSessionLockAndEventAtomically()
    {
        string connectionString = RequireConnectionString();
        string suffix = NewSuffix();
        using var host = CreateHost(connectionString, suffix);
        await host.StartAsync(TestContext.Current.CancellationToken);
        try
        {
            var lotId = await SeedLotAsync(host);

            var result = await ComposeAsync(host, lotId, "auctioneer-1");

            result.IsSuccess.ShouldBeTrue();
            var sessionId = result.Value.AuctionSessionId;
            using var scope = host.Services.CreateScope();
            var store = scope.ServiceProvider.GetRequiredService<IDocumentStore>();
            using var session = store.LightweightSession();
            var document = await session.LoadAsync<AuctionSessionDocument>(sessionId, TestContext.Current.CancellationToken);
            document.ShouldNotBeNull();
            document.Lots.Count.ShouldBe(1);
            document.Lots[0].ReservePricePerKgRupiah.ShouldBe(30000L);
            document.TickIntervalMilliseconds.ShouldBe(1000);
            document.ComposedBy.ShouldBe("auctioneer-1");
            document.IsCancelled.ShouldBeFalse();
            var lotLock = await session.LoadAsync<AuctionLotLockDocument>(lotId, TestContext.Current.CancellationToken);
            lotLock.ShouldNotBeNull();
            lotLock!.AuctionSessionId.ShouldBe(sessionId);
            await OutboxTestHost.WaitUntilAsync(
                () => AuctionSessionEventRecorder.ComposedCount(sessionId) == 1,
                "composed event delivery against real PostgreSQL");

            using var getScope = host.Services.CreateScope();
            var getBus = getScope.ServiceProvider.GetRequiredService<IMessageBus>();
            var fetched = await getBus.InvokeAsync<Result<AuctionSessionResponse>>(
                new GetAuctionSessionQuery(sessionId),
                TestContext.Current.CancellationToken);
            fetched.IsSuccess.ShouldBeTrue();
            fetched.Value.Lots[0].ReservePricePerKgRupiah.ShouldBe(30000L);
            fetched.Value.IsCancelled.ShouldBeFalse();
        } finally
        {
            await StopAndDropAsync(host, connectionString, suffix);
        }
    }

    [Fact]
    public async Task Compose_WhenLotAlreadyScheduled_RollsBackSessionLockAndEvent()
    {
        string connectionString = RequireConnectionString();
        string suffix = NewSuffix();
        using var host = CreateHost(connectionString, suffix);
        await host.StartAsync(TestContext.Current.CancellationToken);
        try
        {
            var lotId = await SeedLotAsync(host);
            var first = await ComposeAsync(host, lotId, "auctioneer-1");
            first.IsSuccess.ShouldBeTrue();

            var second = await ComposeAsync(host, lotId, "auctioneer-2");

            second.IsFailure.ShouldBeTrue();
            second.Errors.Select(error => error.Code).ShouldContain(AuctionSessionErrorCodes.LotAlreadyInActiveSession);
            await OutboxTestHost.WaitUntilAsync(
                () => AuctionSessionEventRecorder.ComposedCount(first.Value.AuctionSessionId) == 1,
                "first composed event delivery");
            using var scope = host.Services.CreateScope();
            var store = scope.ServiceProvider.GetRequiredService<IDocumentStore>();
            using var session = store.LightweightSession();
            (await session.Query<AuctionSessionDocument>().CountAsync(TestContext.Current.CancellationToken)).ShouldBe(1);
            (await session.Query<AuctionLotLockDocument>().CountAsync(TestContext.Current.CancellationToken)).ShouldBe(1);
            AuctionSessionEventRecorder.ComposedCount(first.Value.AuctionSessionId).ShouldBe(1);
        } finally
        {
            await StopAndDropAsync(host, connectionString, suffix);
        }
    }

    [Fact]
    public async Task Compose_TwoConcurrentRequestsForSameLot_ExactlyOneSucceeds()
    {
        string connectionString = RequireConnectionString();
        string suffix = NewSuffix();
        using var host = CreateHost(connectionString, suffix);
        await host.StartAsync(TestContext.Current.CancellationToken);
        try
        {
            var lotId = await SeedLotAsync(host);

            var outcomes = await Task.WhenAll(
                Task.Run(() => ComposeOutcomeAsync(host, lotId, "auctioneer-1")),
                Task.Run(() => ComposeOutcomeAsync(host, lotId, "auctioneer-2")));

            outcomes.Count(outcome => outcome.SessionId is not null).ShouldBe(1);
            var loser = outcomes.Single(outcome => outcome.SessionId is null);
            (loser.ErrorCode == AuctionSessionErrorCodes.LotAlreadyInActiveSession || loser.IsTransactionalConflict).ShouldBeTrue();
            var winnerSessionId = outcomes.Single(outcome => outcome.SessionId is not null).SessionId!.Value;

            using var scope = host.Services.CreateScope();
            var store = scope.ServiceProvider.GetRequiredService<IDocumentStore>();
            using var session = store.LightweightSession();
            (await session.Query<AuctionSessionDocument>().CountAsync(TestContext.Current.CancellationToken)).ShouldBe(1);
            var locks = await session.Query<AuctionLotLockDocument>().ToListAsync(TestContext.Current.CancellationToken);
            locks.Count.ShouldBe(1);
            locks[0].AuctionSessionId.ShouldBe(winnerSessionId);
            await OutboxTestHost.WaitUntilAsync(
                () => AuctionSessionEventRecorder.ComposedCount(winnerSessionId) == 1,
                "winner composed event delivery");
        } finally
        {
            await StopAndDropAsync(host, connectionString, suffix);
        }
    }

    [Fact]
    public async Task Cancel_TwoConcurrentRequests_ExactlyOneSucceedsAndReleasesLots()
    {
        string connectionString = RequireConnectionString();
        string suffix = NewSuffix();
        using var host = CreateHost(connectionString, suffix);
        await host.StartAsync(TestContext.Current.CancellationToken);
        try
        {
            var lotId = await SeedLotAsync(host);
            var composed = await ComposeAsync(host, lotId, "auctioneer-1");
            composed.IsSuccess.ShouldBeTrue();
            var sessionId = composed.Value.AuctionSessionId;

            var outcomes = await Task.WhenAll(
                Task.Run(() => CancelOutcomeAsync(host, sessionId, "auctioneer-1")),
                Task.Run(() => CancelOutcomeAsync(host, sessionId, "auctioneer-2")));

            outcomes.Count(outcome => outcome.Succeeded).ShouldBe(1);
            var loser = outcomes.Single(outcome => !outcome.Succeeded);
            (loser.ErrorCode == AuctionSessionErrorCodes.AlreadyCancelled || loser.IsTransactionalConflict).ShouldBeTrue();

            using var scope = host.Services.CreateScope();
            var store = scope.ServiceProvider.GetRequiredService<IDocumentStore>();
            using var session = store.LightweightSession();
            var document = await session.LoadAsync<AuctionSessionDocument>(sessionId, TestContext.Current.CancellationToken);
            document.ShouldNotBeNull();
            document!.IsCancelled.ShouldBeTrue();
            (await session.Query<AuctionLotLockDocument>().CountAsync(TestContext.Current.CancellationToken)).ShouldBe(0);
            await OutboxTestHost.WaitUntilAsync(
                () => AuctionSessionEventRecorder.CancelledCount(sessionId) == 1,
                "cancelled event delivery");
        } finally
        {
            await StopAndDropAsync(host, connectionString, suffix);
        }
    }

    [Fact]
    public async Task Compose_WithUnknownLot_PersistsNothing()
    {
        string connectionString = RequireConnectionString();
        string suffix = NewSuffix();
        using var host = CreateHost(connectionString, suffix);
        await host.StartAsync(TestContext.Current.CancellationToken);
        try
        {
            var result = await ComposeAsync(host, Guid.NewGuid(), "auctioneer-1");

            result.IsFailure.ShouldBeTrue();
            result.Errors.Select(error => error.Code).ShouldBe([AuctionSessionErrorCodes.LotNotFound]);
            using var scope = host.Services.CreateScope();
            var store = scope.ServiceProvider.GetRequiredService<IDocumentStore>();
            using var session = store.LightweightSession();
            (await session.Query<AuctionSessionDocument>().CountAsync(TestContext.Current.CancellationToken)).ShouldBe(0);
            (await session.Query<AuctionLotLockDocument>().CountAsync(TestContext.Current.CancellationToken)).ShouldBe(0);
        } finally
        {
            await StopAndDropAsync(host, connectionString, suffix);
        }
    }

    [Fact]
    public async Task Cancel_ThenComposeSameLotAgain_PersistsNewSession()
    {
        string connectionString = RequireConnectionString();
        string suffix = NewSuffix();
        using var host = CreateHost(connectionString, suffix);
        await host.StartAsync(TestContext.Current.CancellationToken);
        try
        {
            var lotId = await SeedLotAsync(host);
            var composed = await ComposeAsync(host, lotId, "auctioneer-1");
            composed.IsSuccess.ShouldBeTrue();

            var cancelled = await CancelAsync(host, composed.Value.AuctionSessionId, "auctioneer-1");
            cancelled.IsSuccess.ShouldBeTrue();

            var recomposed = await ComposeAsync(host, lotId, "auctioneer-2");
            recomposed.IsSuccess.ShouldBeTrue();
            recomposed.Value.AuctionSessionId.ShouldNotBe(composed.Value.AuctionSessionId);
        } finally
        {
            await StopAndDropAsync(host, connectionString, suffix);
        }
    }

    private static string RequireConnectionString()
    {
        string? connectionString = Environment.GetEnvironmentVariable(ConnectionEnvironmentVariable);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            Assert.Skip($"Environment variable {ConnectionEnvironmentVariable} is not set; copy the AppHost PostgreSQL connection string from the api resource environment to run this infrastructure test.");
        }

        return connectionString;
    }

    private static string NewSuffix() => Guid.NewGuid().ToString("N")[..8];

    private static IHost CreateHost(string connectionString, string suffix)
    {
        string eventsSchema = $"auction_test_{suffix}";
        string landingSchema = $"auction_test_{suffix}_landing";
        string auctionSchema = $"auction_test_{suffix}_auction";
        string wolverineSchema = $"auction_test_{suffix}_wolverine";
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                [AuctionModuleExtensions.SchemaNameConfigurationKey] = auctionSchema,
            })
            .Build();
        return Host.CreateDefaultBuilder()
            .UseEnvironment("Development")
            .ConfigureServices(services =>
            {
                var marten = services.AddMarten(options =>
                    {
                        options.Connection(connectionString);
                        options.Events.DatabaseSchemaName = eventsSchema;
                    })
                    .IntegrateWithWolverine(integration =>
                    {
                        integration.MainDatabaseConnectionString = connectionString;
                        integration.MessageStorageSchemaName = wolverineSchema;
                    });
                marten.UseLightweightSessions();
                marten.ApplyAllDatabaseChangesOnStartup();
                services.AddLandingModule(new ConfigurationBuilder().Build());
                services.AddAuctionModule(configuration);
                services.ConfigureMarten(options =>
                {
                    options.Schema.For<LotListItem>().DatabaseSchemaName(landingSchema);
                    options.Schema.For<LandingSummary>().DatabaseSchemaName(landingSchema);
                });
            })
            .UseWolverine(options =>
            {
                options.Policies.AutoApplyTransactions();
                options.Policies.UseDurableLocalQueues();
                options.Policies.OnException<DbException>()
                    .RetryWithCooldown(_retryDelays)
                    .WithFullJitter()
                    .Then.MoveToErrorQueue();
                options.Policies.OnException<TimeoutException>()
                    .RetryWithCooldown(_retryDelays)
                    .WithFullJitter()
                    .Then.MoveToErrorQueue();
                options.Policies.OnException<Exception>()
                    .RetryWithCooldown(_retryDelays)
                    .WithFullJitter()
                    .Then.MoveToErrorQueue();
                options.Discovery.IncludeAssembly(typeof(AuctionSessionDocument).Assembly);
                options.Discovery.IncludeAssembly(typeof(ILotRepository).Assembly);
                options.Discovery.IncludeAssembly(typeof(AuctionSessionEventRecorder).Assembly);
            })
            .Build();
    }

    private static async Task StopAndDropAsync(IHost host, string connectionString, string suffix)
    {
        await host.StopAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
        await DropSchemasAsync(connectionString, suffix).ConfigureAwait(false);
    }

    [SuppressMessage("Security", "CA2100:Review SQL queries for security vulnerabilities", Justification = "The command only drops schemas whose generated names are validated against the test-owned prefix before use; identifiers cannot be sent as parameters.")]
    private static async Task DropSchemasAsync(string connectionString, string suffix)
    {
        string[] schemaNames =
        [
            $"auction_test_{suffix}",
            $"auction_test_{suffix}_landing",
            $"auction_test_{suffix}_auction",
            $"auction_test_{suffix}_wolverine",
        ];
        foreach (string schemaName in schemaNames)
        {
            if (!schemaName.StartsWith("auction_test_", StringComparison.Ordinal)
                || !schemaName.All(character => char.IsLetterOrDigit(character) || character == '_'))
            {
                throw new InvalidOperationException("Refusing to drop schemas outside the auction test namespace.");
            }
        }

        using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
        foreach (string schemaName in schemaNames)
        {
            using var command = connection.CreateCommand();
            command.CommandText = $"DROP SCHEMA IF EXISTS \"{schemaName}\" CASCADE";
            await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
        }
    }

    private static async Task<Guid> SeedLotAsync(IHost host)
    {
        using var scope = host.Services.CreateScope();
        var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
        var landingResult = await bus.InvokeAsync<Result<LandingResponse>>(
            new RecordLandingCommand("KM Auction Test", "REG-1", "Budi", "571", "2026-01-02T03:00:00Z", "officer-1"),
            TestContext.Current.CancellationToken).ConfigureAwait(false);
        landingResult.IsSuccess.ShouldBeTrue();
        var lotResult = await bus.InvokeAsync<Result<LotResponse>>(
            new CreateLotCommand(landingResult.Value.LandingId, "SKJ", "A", 12.50m, 30000L, "officer-1"),
            TestContext.Current.CancellationToken).ConfigureAwait(false);
        lotResult.IsSuccess.ShouldBeTrue();
        return lotResult.Value.LotId;
    }

    private static async Task<Result<AuctionSessionResponse>> ComposeAsync(IHost host, Guid lotId, string composedBy)
    {
        using var scope = host.Services.CreateScope();
        var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
        var command = new ComposeAuctionSessionCommand(
            [new AuctionSessionLotRequest(lotId, 50000L, 5000L)],
            1000,
            composedBy);
        return await bus.InvokeAsync<Result<AuctionSessionResponse>>(command, TestContext.Current.CancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result<AuctionSessionResponse>> CancelAsync(IHost host, Guid sessionId, string cancelledBy)
    {
        using var scope = host.Services.CreateScope();
        var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
        return await bus.InvokeAsync<Result<AuctionSessionResponse>>(
            new CancelAuctionSessionCommand(sessionId, cancelledBy),
            TestContext.Current.CancellationToken).ConfigureAwait(false);
    }

    private static async Task<ComposeOutcome> ComposeOutcomeAsync(IHost host, Guid lotId, string composedBy)
    {
        try
        {
            var result = await ComposeAsync(host, lotId, composedBy).ConfigureAwait(false);
            return result.IsSuccess
                ? new ComposeOutcome(result.Value.AuctionSessionId, null, false)
                : new ComposeOutcome(null, result.Errors[0].Code, false);
        } catch (Exception exception)
        {
            bool isTransactionalConflict = TransactionalConflictErrorMapper.TryMap(exception, out _);
            return new ComposeOutcome(null, null, isTransactionalConflict);
        }
    }

    private static async Task<CancelOutcome> CancelOutcomeAsync(IHost host, Guid sessionId, string cancelledBy)
    {
        try
        {
            var result = await CancelAsync(host, sessionId, cancelledBy).ConfigureAwait(false);
            return result.IsSuccess
                ? new CancelOutcome(true, null, false)
                : new CancelOutcome(false, result.Errors[0].Code, false);
        } catch (Exception exception)
        {
            bool isTransactionalConflict = TransactionalConflictErrorMapper.TryMap(exception, out _);
            return new CancelOutcome(false, null, isTransactionalConflict);
        }
    }

    private sealed record ComposeOutcome(Guid? SessionId, string? ErrorCode, bool IsTransactionalConflict);

    private sealed record CancelOutcome(bool Succeeded, string? ErrorCode, bool IsTransactionalConflict);
}
