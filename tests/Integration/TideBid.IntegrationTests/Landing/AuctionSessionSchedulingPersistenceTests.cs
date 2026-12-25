using System.Data.Common;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using Marten;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;
using Shouldly;
using TideBid.Auction.Contracts.V1;
using TideBid.BuildingBlocks.Contracts.Events;
using TideBid.Landing.Application.Lots;
using TideBid.Landing.Application.LotScheduling;
using TideBid.Landing.Domain.Landings;
using TideBid.Landing.Domain.Lots;
using TideBid.Landing.Infrastructure;
using TideBid.Landing.Infrastructure.Projections;
using Wolverine;
using Wolverine.Marten;

namespace TideBid.IntegrationTests.Landing;

[SuppressMessage("Naming", "CA1707:Identifiers should not contain underscores", Justification = "Test names follow the Method_State_Expected convention required by the project testing rules.")]
[Trait("Category", "Landing")]
[Trait("Requirement", "FR-03")]
public sealed class AuctionSessionSchedulingPersistenceTests
{
    private const string ConnectionEnvironmentVariable = "TIDEBID_TEST_POSTGRESQL_CONNECTION";

    private static readonly LandingId _landingId = LandingId.FromGuid(Guid.Parse("01890f3a-7c2d-7e1a-9b3c-1234567890ac"));

    private static readonly DateTimeOffset _createdAtUtc = new(2026, 1, 2, 4, 0, 0, TimeSpan.Zero);

    private static readonly DateTimeOffset _t1 = new(2026, 1, 2, 5, 0, 0, TimeSpan.Zero);

    private static readonly DateTimeOffset _t2 = new(2026, 1, 2, 6, 0, 0, TimeSpan.Zero);

    private static readonly DateTimeOffset _t3 = new(2026, 1, 2, 7, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Composed_SchedulesLot_AndProjectsScheduledStatus()
    {
        var sessionA = Guid.NewGuid();
        var run = await StartRunAsync();
        try
        {
            await PublishAndWaitAsync(run, Composed(sessionA, run.LotId, _t1));

            var item = await LoadListItemAsync(run, run.LotId);
            item.Status.ShouldBe(LotListStatus.Scheduled);
            item.AuctionSessionId.ShouldBe(sessionA);
            (await SchedulingEventsAsync(run, run.LotId)).ShouldBe([$"Scheduled:{sessionA}"]);
            var scheduled = await ListAsync(run, LotListStatus.Scheduled);
            scheduled.TotalCount.ShouldBe(1);
            scheduled.Items[0].Status.ShouldBe(LotListStatus.Scheduled);
        } finally
        {
            await run.DisposeAsync();
        }
    }

    [Fact]
    public async Task Cancelled_AfterComposed_DeschedulesLot_AndProjectsAvailableStatus()
    {
        var sessionA = Guid.NewGuid();
        var run = await StartRunAsync();
        try
        {
            await PublishAndWaitAsync(run, Composed(sessionA, run.LotId, _t1));
            await PublishAndWaitAsync(run, Cancelled(sessionA, run.LotId, _t2));

            var item = await LoadListItemAsync(run, run.LotId);
            item.Status.ShouldBe(LotListStatus.Available);
            item.AuctionSessionId.ShouldBeNull();
            (await SchedulingEventsAsync(run, run.LotId)).ShouldBe([$"Scheduled:{sessionA}", $"Descheduled:{sessionA}"]);
        } finally
        {
            await run.DisposeAsync();
        }
    }

    [Fact]
    public async Task Composed_AfterCancelled_ReschedulesLotForNewSession()
    {
        var sessionA = Guid.NewGuid();
        var sessionB = Guid.NewGuid();
        var run = await StartRunAsync();
        try
        {
            await PublishAndWaitAsync(run, Composed(sessionA, run.LotId, _t1));
            await PublishAndWaitAsync(run, Cancelled(sessionA, run.LotId, _t2));
            await PublishAndWaitAsync(run, Composed(sessionB, run.LotId, _t3));

            var item = await LoadListItemAsync(run, run.LotId);
            item.Status.ShouldBe(LotListStatus.Scheduled);
            item.AuctionSessionId.ShouldBe(sessionB);
            (await SchedulingEventsAsync(run, run.LotId)).ShouldBe(
                [$"Scheduled:{sessionA}", $"Descheduled:{sessionA}", $"Scheduled:{sessionB}"]);
        } finally
        {
            await run.DisposeAsync();
        }
    }

    [Fact]
    public async Task DuplicateComposed_SameEventId_RecordsLotScheduledOnce()
    {
        var sessionA = Guid.NewGuid();
        var run = await StartRunAsync();
        try
        {
            var composed = Composed(sessionA, run.LotId, _t1);
            await PublishAndWaitAsync(run, composed);
            await PublishAsync(run, composed);
            await PublishAndWaitAsync(run, Cancelled(sessionA, run.LotId, _t2));

            (await SchedulingEventsAsync(run, run.LotId)).ShouldBe([$"Scheduled:{sessionA}", $"Descheduled:{sessionA}"]);
        } finally
        {
            await run.DisposeAsync();
        }
    }

    [Fact]
    public async Task CancelledArrivingBeforeComposed_KeepsLotAvailable()
    {
        var sessionA = Guid.NewGuid();
        var run = await StartRunAsync();
        try
        {
            await PublishAndWaitAsync(run, Cancelled(sessionA, run.LotId, _t2));
            await PublishAndWaitAsync(run, Composed(sessionA, run.LotId, _t1));

            var item = await LoadListItemAsync(run, run.LotId);
            item.Status.ShouldBe(LotListStatus.Available);
            item.AuctionSessionId.ShouldBeNull();
            (await SchedulingEventsAsync(run, run.LotId)).ShouldBeEmpty();
        } finally
        {
            await run.DisposeAsync();
        }
    }

    [Fact]
    public async Task CancelledForOtherSessionArrivingAfterCompose_KeepsLotScheduledForCurrentSession()
    {
        var sessionA = Guid.NewGuid();
        var sessionB = Guid.NewGuid();
        var run = await StartRunAsync();
        try
        {
            await PublishAndWaitAsync(run, Composed(sessionA, run.LotId, _t1));
            await PublishAndWaitAsync(run, Composed(sessionB, run.LotId, _t2));
            await PublishAndWaitAsync(run, Cancelled(sessionA, run.LotId, _t3));

            var item = await LoadListItemAsync(run, run.LotId);
            item.Status.ShouldBe(LotListStatus.Scheduled);
            item.AuctionSessionId.ShouldBe(sessionB);
            (await SchedulingEventsAsync(run, run.LotId)).ShouldBe([$"Scheduled:{sessionA}", $"Scheduled:{sessionB}"]);
        } finally
        {
            await run.DisposeAsync();
        }
    }

    [Fact]
    public async Task LateComposed_DoesNotOverwriteNewerCompose()
    {
        var sessionA = Guid.NewGuid();
        var sessionB = Guid.NewGuid();
        var run = await StartRunAsync();
        try
        {
            await PublishAndWaitAsync(run, Composed(sessionB, run.LotId, _t2));
            await PublishAndWaitAsync(run, Composed(sessionA, run.LotId, _t1));

            var item = await LoadListItemAsync(run, run.LotId);
            item.Status.ShouldBe(LotListStatus.Scheduled);
            item.AuctionSessionId.ShouldBe(sessionB);
            (await SchedulingEventsAsync(run, run.LotId)).ShouldBe([$"Scheduled:{sessionB}"]);
        } finally
        {
            await run.DisposeAsync();
        }
    }

    private static AuctionSessionComposed Composed(Guid sessionId, Guid lotId, DateTimeOffset occurredAtUtc)
    {
        return new AuctionSessionComposed(sessionId, [lotId])
        {
            EventId = Guid.CreateVersion7(occurredAtUtc),
            OccurredAt = occurredAtUtc
        };
    }

    private static AuctionSessionCancelled Cancelled(Guid sessionId, Guid lotId, DateTimeOffset occurredAtUtc)
    {
        return new AuctionSessionCancelled(sessionId, [lotId])
        {
            EventId = Guid.CreateVersion7(occurredAtUtc),
            OccurredAt = occurredAtUtc
        };
    }

    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "The created host is owned by the returned Run and disposed in Run.DisposeAsync.")]
    private static async Task<Run> StartRunAsync()
    {
        string connectionString = RequireConnectionString();
        string suffix = Guid.NewGuid().ToString("N")[..8];
        string eventsSchema = $"landing_sched_{suffix}_events";
        string landingSchema = $"landing_sched_{suffix}_landing";
        string wolverineSchema = $"landing_sched_{suffix}_wlvn";
        var host = CreateHost(connectionString, eventsSchema, landingSchema, wolverineSchema);
        await host.StartAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
        var run = new Run(host, connectionString, eventsSchema, landingSchema, wolverineSchema, Guid.NewGuid());
        await SeedLotAsync(run).ConfigureAwait(false);
        return run;
    }

    private static async Task SeedLotAsync(Run run)
    {
        var store = run.Host.Services.GetRequiredService<IDocumentStore>();
        using var session = store.LightweightSession();
        var lotId = LotId.FromGuid(run.LotId);
        session.Events.StartStream(
            run.LotId,
            new LotRegistered(lotId, _landingId, "SKJ", 10m, 20000L, _createdAtUtc, "officer-1"),
            new LotGraded(lotId, "A", _createdAtUtc, "officer-1"));
        await session.SaveChangesAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
    }

    private static async Task PublishAsync<T>(Run run, T message)
        where T : IntegrationEvent
    {
        ArgumentNullException.ThrowIfNull(message);
        using var scope = run.Host.Services.CreateScope();
        var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
        await bus.PublishAsync(message).ConfigureAwait(false);
    }

    private static async Task PublishAndWaitAsync<T>(Run run, T message)
        where T : IntegrationEvent
    {
        ArgumentNullException.ThrowIfNull(message);
        await PublishAsync(run, message).ConfigureAwait(false);
        var store = run.Host.Services.GetRequiredService<IDocumentStore>();
        await WaitUntilAsync(async () =>
        {
            using var session = store.LightweightSession();
            var processed = await session.LoadAsync<ProcessedAuctionSessionEvent>(message.EventId, TestContext.Current.CancellationToken).ConfigureAwait(false);
            return processed is not null;
        }, $"processed marker for event {message.EventId}").ConfigureAwait(false);
    }

    private static async Task<LotListItem> LoadListItemAsync(Run run, Guid lotId)
    {
        var store = run.Host.Services.GetRequiredService<IDocumentStore>();
        using var session = store.QuerySession();
        var item = await session.LoadAsync<LotListItem>(lotId, TestContext.Current.CancellationToken).ConfigureAwait(false);
        item.ShouldNotBeNull();
        return item;
    }

    private static async Task<List<string>> SchedulingEventsAsync(Run run, Guid lotId)
    {
        var store = run.Host.Services.GetRequiredService<IDocumentStore>();
        using var session = store.QuerySession();
        var stream = await session.Events.FetchStreamAsync(lotId, token: TestContext.Current.CancellationToken).ConfigureAwait(false);
        return stream.Select(streamEvent => streamEvent.Data switch
        {
            LotScheduled scheduled => $"Scheduled:{scheduled.AuctionSessionId}",
            LotDescheduled descheduled => $"Descheduled:{descheduled.AuctionSessionId}",
            _ => null
        }).Where(name => name is not null).Select(name => name!).ToList();
    }

    private static async Task<LotListPage> ListAsync(Run run, string status)
    {
        using var scope = run.Host.Services.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<ILotListRepository>();
        return await repository.ListAsync(1, 20, descending: false, status, TestContext.Current.CancellationToken).ConfigureAwait(false);
    }

    private static async Task WaitUntilAsync(Func<Task<bool>> condition, string because, int timeoutSeconds = 30)
    {
        ArgumentNullException.ThrowIfNull(condition);
        var stopwatch = Stopwatch.StartNew();
        while (!await condition().ConfigureAwait(false))
        {
            if (stopwatch.Elapsed > TimeSpan.FromSeconds(timeoutSeconds))
            {
                Assert.Fail($"Timed out waiting: {because}");
            }

            await Task.Delay(100, TestContext.Current.CancellationToken).ConfigureAwait(false);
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

    private static IHost CreateHost(string connectionString, string eventsSchema, string landingSchema, string wolverineSchema)
    {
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
                services.ConfigureMarten(options =>
                {
                    options.Schema.For<LotListItem>().DatabaseSchemaName(landingSchema);
                    options.Schema.For<LandingSummary>().DatabaseSchemaName(landingSchema);
                    options.Schema.For<LotSchedulingState>().DatabaseSchemaName(landingSchema);
                    options.Schema.For<LotSchedulingCancellation>().DatabaseSchemaName(landingSchema);
                    options.Schema.For<ProcessedAuctionSessionEvent>().DatabaseSchemaName(landingSchema);
                });
            })
            .UseWolverine(options =>
            {
                options.Policies.AutoApplyTransactions();
                options.Policies.UseDurableLocalQueues();
            })
            .Build();
    }

    [SuppressMessage("Security", "CA2100:Review SQL queries for security vulnerabilities", Justification = "The command only drops schemas whose generated names are validated against the test-owned prefix before use; identifiers cannot be sent as parameters.")]
    private static async Task DropSchemasAsync(string connectionString, params string[] schemaNames)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        ArgumentNullException.ThrowIfNull(schemaNames);
        foreach (string schemaName in schemaNames)
        {
            if (!IsTestSchemaName(schemaName))
            {
                throw new InvalidOperationException("Refusing to drop schemas outside the lot scheduling test namespace.");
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

    private static bool IsTestSchemaName(string schemaName) =>
        schemaName.StartsWith("landing_sched_", StringComparison.Ordinal)
        && schemaName.All(character => char.IsLetterOrDigit(character) || character == '_');

    private sealed class Run(IHost host, string connectionString, string eventsSchema, string landingSchema, string wolverineSchema, Guid lotId) : IAsyncDisposable
    {
        public IHost Host { get; } = host;

        public Guid LotId { get; } = lotId;

        public async ValueTask DisposeAsync()
        {
            await Host.StopAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
            Host.Dispose();
            await DropSchemasAsync(connectionString, eventsSchema, landingSchema, wolverineSchema).ConfigureAwait(false);
        }
    }
}
