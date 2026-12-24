using System.Diagnostics.CodeAnalysis;
using Marten;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Shouldly;
using TideBid.BuildingBlocks.Results;
using TideBid.Landing.Application.Landings;
using TideBid.Landing.Application.Lots;
using TideBid.Landing.Contracts.Landings;
using TideBid.Landing.Contracts.Lots;
using TideBid.Landing.Domain.Landings;
using TideBid.Landing.Domain.Lots;
using TideBid.Landing.Infrastructure;
using Wolverine;
using Wolverine.Marten;

namespace TideBid.IntegrationTests.Landing;

[SuppressMessage("Naming", "CA1707:Identifiers should not contain underscores", Justification = "Test names follow the Method_State_Expected convention required by the project testing rules.")]
[SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "The test intentionally captures any escaped exception to assert that none escape the write path.")]
[Trait("Category", "Landing")]
[Trait("Requirement", "FR-02")]
public sealed class LotPersistenceTests
{
    private const string ConnectionEnvironmentVariable = "TIDEBID_TEST_POSTGRESQL_CONNECTION";

    private const int ParallelWriters = 5;

    private const int Rounds = 10;

    [Fact]
    public async Task CreateLot_FirstLot_SealsLandingAndCreatesLotStream()
    {
        string connectionString = RequireConnectionString();
        using var host = CreateHost(connectionString);
        await host.StartAsync(TestContext.Current.CancellationToken);
        try
        {
            var landingId = await RecordLandingAsync(host);
            var created = await CreateLotAsync(host, landingId, "SKJ", "A", 12.50m, 30000L);

            created.IsSuccess.ShouldBeTrue();
            created.Value.Version.ShouldBe(2);
            (await FetchStreamEventTypeNamesAsync(host, landingId)).ShouldBe(["LandingRecorded", "LandingSealed"]);
            (await FetchStreamEventTypeNamesAsync(host, created.Value.LotId)).ShouldBe(["LotRegistered", "LotGraded"]);

            var landing = await GetLandingAsync(host, landingId);
            landing.IsSealed.ShouldBeTrue();
            landing.Version.ShouldBe(2);
        } finally
        {
            await host.StopAsync(TestContext.Current.CancellationToken);
        }
    }

    [Fact]
    public async Task AppendNewLot_WhenLotStreamCollides_LeavesNoPartialData()
    {
        string connectionString = RequireConnectionString();
        using var host = CreateHost(connectionString);
        await host.StartAsync(TestContext.Current.CancellationToken);
        try
        {
            var sealedLandingId = await RecordLandingAsync(host);
            var firstLot = await CreateLotAsync(host, sealedLandingId, "SKJ", "A", 12.50m, 30000L);
            firstLot.IsSuccess.ShouldBeTrue();

            var targetLandingId = await RecordLandingAsync(host);
            using var scope = host.Services.CreateScope();
            var landingRepository = scope.ServiceProvider.GetRequiredService<ILandingRepository>();
            var lotRepository = scope.ServiceProvider.GetRequiredService<ILotRepository>();
            var timeProvider = scope.ServiceProvider.GetRequiredService<TimeProvider>();
            var targetLanding = await landingRepository.LoadAsync(LandingId.FromGuid(targetLandingId), TestContext.Current.CancellationToken);
            targetLanding.ShouldNotBeNull();
            long expectedVersion = targetLanding.Version;
            targetLanding.Seal("officer-1", timeProvider.GetUtcNow()).ShouldBeOfType<Result>();

            var declaration = LotDeclaration.TryCreate("YFT", "B", 9.75m, 28000L).Value;
            var collidingLot = Lot.Register(
                LotId.FromGuid(firstLot.Value.LotId),
                LandingId.FromGuid(targetLandingId),
                declaration.Species,
                declaration.Weight,
                declaration.ReservePricePerKg,
                "officer-1",
                timeProvider.GetUtcNow()).Value;
            collidingLot.AssignGrade(declaration.Grade, "officer-1", timeProvider.GetUtcNow()).ShouldBeOfType<Result>();

            var appended = await lotRepository.AppendNewLotAsync(
                collidingLot,
                targetLanding,
                expectedVersion,
                TestContext.Current.CancellationToken);

            appended.IsFailure.ShouldBeTrue();
            appended.Errors[0].Code.ShouldBe(LotErrorCodes.VersionConflict);
            (await FetchStreamEventTypeNamesAsync(host, targetLandingId)).ShouldBe(["LandingRecorded"]);
            (await FetchStreamEventTypeNamesAsync(host, firstLot.Value.LotId)).ShouldBe(["LotRegistered", "LotGraded"]);
        } finally
        {
            await host.StopAsync(TestContext.Current.CancellationToken);
        }
    }

    [Fact]
    public async Task CreateLot_SecondLot_DoesNotAddAnotherSealEvent()
    {
        string connectionString = RequireConnectionString();
        using var host = CreateHost(connectionString);
        await host.StartAsync(TestContext.Current.CancellationToken);
        try
        {
            var landingId = await RecordLandingAsync(host);
            var first = await CreateLotAsync(host, landingId, "SKJ", "A", 12.50m, 30000L);
            var second = await CreateLotAsync(host, landingId, "YFT", "B", 8.25m, 41000L);

            first.IsSuccess.ShouldBeTrue();
            second.IsSuccess.ShouldBeTrue();
            (await FetchStreamEventTypeNamesAsync(host, landingId)).ShouldBe(["LandingRecorded", "LandingSealed"]);
            (await FetchStreamEventTypeNamesAsync(host, first.Value.LotId)).ShouldBe(["LotRegistered", "LotGraded"]);
            (await FetchStreamEventTypeNamesAsync(host, second.Value.LotId)).ShouldBe(["LotRegistered", "LotGraded"]);

            var landing = await GetLandingAsync(host, landingId);
            landing.Version.ShouldBe(2);
            landing.IsSealed.ShouldBeTrue();
        } finally
        {
            await host.StopAsync(TestContext.Current.CancellationToken);
        }
    }

    [Fact]
    public async Task AppendNewLot_ParallelFirstLots_ExactlyOneWinsLosersConflictAndRetrySucceeds()
    {
        string connectionString = RequireConnectionString();
        using var host = CreateHost(connectionString);
        await host.StartAsync(TestContext.Current.CancellationToken);
        try
        {
            for (int round = 1; round <= Rounds; round++)
            {
                var landingId = await RecordLandingAsync(host);
                var writers = await LoadParallelWritersAsync(host, landingId);
                var outcomes = await AppendInParallelAsync(host, writers);

                outcomes.ShouldAllBe(outcome => outcome.Exception == null, $"Round {round}: an exception escaped the atomic append path.");
                outcomes.Count(outcome => outcome.ResultCode is null).ShouldBe(1, $"Round {round}: exactly one parallel first lot must succeed.");
                outcomes.Where(outcome => outcome.ResultCode != null)
                    .ShouldAllBe(outcome => outcome.ResultCode == LotErrorCodes.VersionConflict, $"Round {round}: every losing first lot must return Lot.VersionConflict.");
                (await FetchStreamEventTypeNamesAsync(host, landingId)).ShouldBe(["LandingRecorded", "LandingSealed"], $"Round {round}: the landing stream must contain exactly one seal.");

                foreach (var loser in outcomes.Where(outcome => outcome.ResultCode != null))
                {
                    (await FetchStreamEventTypeNamesAsync(host, loser.LotId)).ShouldBeEmpty($"Round {round}: a losing lot stream must not contain partial data.");
                }

                var winner = outcomes.Single(outcome => outcome.ResultCode is null);
                (await FetchStreamEventTypeNamesAsync(host, winner.LotId)).ShouldBe(["LotRegistered", "LotGraded"]);
                int loserIndex = writers.FindIndex(writer => writer.Lot.Id.Value == outcomes.First(outcome => outcome.ResultCode != null).LotId);
                var retried = await CreateLotAsync(host, landingId, Species.All[loserIndex].Code, "C", 7.50m, 26000L);
                retried.IsSuccess.ShouldBeTrue($"Round {round}: retrying a losing first lot must succeed.");
                (await FetchStreamEventTypeNamesAsync(host, landingId)).ShouldBe(["LandingRecorded", "LandingSealed"], $"Round {round}: the retry must not add a second seal.");
                (await FetchStreamEventTypeNamesAsync(host, retried.Value.LotId)).ShouldBe(["LotRegistered", "LotGraded"]);
            }
        } finally
        {
            await host.StopAsync(TestContext.Current.CancellationToken);
        }
    }

    [Fact]
    public async Task CorrectLanding_AfterLotCreated_ReturnsLandingSealed()
    {
        string connectionString = RequireConnectionString();
        using var host = CreateHost(connectionString);
        await host.StartAsync(TestContext.Current.CancellationToken);
        try
        {
            var landingId = await RecordLandingAsync(host);
            var created = await CreateLotAsync(host, landingId, "SKJ", "A", 12.50m, 30000L);
            created.IsSuccess.ShouldBeTrue();

            var corrected = await CorrectLandingAsync(host, landingId);

            corrected.IsFailure.ShouldBeTrue();
            corrected.Errors[0].Code.ShouldBe(LandingErrorCodes.Sealed);
            var landing = await GetLandingAsync(host, landingId);
            landing.Version.ShouldBe(2);
        } finally
        {
            await host.StopAsync(TestContext.Current.CancellationToken);
        }
    }

    [Fact]
    public async Task MessageBus_CreateAndGetLot_ExecutesHandlersThroughHostBus()
    {
        string connectionString = RequireConnectionString();
        using var host = CreateHost(connectionString);
        await host.StartAsync(TestContext.Current.CancellationToken);
        try
        {
            var landingId = await RecordLandingAsync(host);
            var created = await CreateLotAsync(host, landingId, "BET", "B", 15.75m, 52000L);
            created.IsSuccess.ShouldBeTrue();

            var fetched = await GetLotAsync(host, created.Value.LotId);

            fetched.LotId.ShouldBe(created.Value.LotId);
            fetched.LandingId.ShouldBe(landingId);
            fetched.SpeciesCode.ShouldBe("BET");
            fetched.SpeciesEnglishName.ShouldBe("Bigeye Tuna");
            fetched.SpeciesScientificName.ShouldBe("Thunnus obesus");
            fetched.Grade.ShouldBe("B");
            fetched.WeightKg.ShouldBe(15.75m);
            fetched.ReservePricePerKgRupiah.ShouldBe(52000L);
            fetched.Version.ShouldBe(2);
            fetched.CreatedAtUtc.ShouldBe(created.Value.CreatedAtUtc);
        } finally
        {
            await host.StopAsync(TestContext.Current.CancellationToken);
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

    private static IHost CreateHost(string connectionString)
    {
        return Host.CreateDefaultBuilder()
            .UseEnvironment("Development")
            .ConfigureServices(services =>
            {
                var marten = services.AddMarten(options =>
                    {
                        options.Connection(connectionString);
                        options.Events.DatabaseSchemaName = "events";
                    })
                    .IntegrateWithWolverine(integration =>
                    {
                        integration.MainDatabaseConnectionString = connectionString;
                        integration.MessageStorageSchemaName = "wolverine";
                    });
                marten.UseLightweightSessions();
                marten.ApplyAllDatabaseChangesOnStartup();
                services.AddLandingModule(new ConfigurationBuilder().Build());
            })
            .UseWolverine(options =>
            {
                options.Policies.AutoApplyTransactions();
            })
            .Build();
    }

    private static async Task<Guid> RecordLandingAsync(IHost host)
    {
        using var scope = host.Services.CreateScope();
        var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
        string suffix = Guid.NewGuid().ToString("N")[..8];
        var command = new RecordLandingCommand($"KM Lot-{suffix}", "REG-1", "Budi", "571", "2026-01-02T03:00:00Z", "officer-1");

        var result = await bus.InvokeAsync<Result<LandingResponse>>(command, TestContext.Current.CancellationToken).ConfigureAwait(false);

        result.IsSuccess.ShouldBeTrue();
        return result.Value.LandingId;
    }

    private static async Task<Result<LotResponse>> CreateLotAsync(IHost host, Guid landingId, string speciesCode, string grade, decimal weightKg, long reservePrice)
    {
        using var scope = host.Services.CreateScope();
        var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
        var command = new CreateLotCommand(landingId, speciesCode, grade, weightKg, reservePrice, "officer-1");

        return await bus.InvokeAsync<Result<LotResponse>>(command, TestContext.Current.CancellationToken).ConfigureAwait(false);
    }

    private static async Task<LandingResponse> GetLandingAsync(IHost host, Guid landingId)
    {
        using var scope = host.Services.CreateScope();
        var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();

        var result = await bus.InvokeAsync<Result<LandingResponse>>(new GetLandingQuery(landingId), TestContext.Current.CancellationToken).ConfigureAwait(false);

        result.IsSuccess.ShouldBeTrue();
        return result.Value;
    }

    private static async Task<LotResponse> GetLotAsync(IHost host, Guid lotId)
    {
        using var scope = host.Services.CreateScope();
        var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();

        var result = await bus.InvokeAsync<Result<LotResponse>>(new GetLotQuery(lotId), TestContext.Current.CancellationToken).ConfigureAwait(false);

        result.IsSuccess.ShouldBeTrue();
        return result.Value;
    }

    private static async Task<Result<LandingResponse>> CorrectLandingAsync(IHost host, Guid landingId)
    {
        using var scope = host.Services.CreateScope();
        var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
        var command = new CorrectLandingCommand(landingId, "KM Corrected", "REG-1", "Budi", "571", "2026-01-02T03:00:00Z", "officer-1", 2L);

        return await bus.InvokeAsync<Result<LandingResponse>>(command, TestContext.Current.CancellationToken).ConfigureAwait(false);
    }

    private static async Task<List<string>> FetchStreamEventTypeNamesAsync(IHost host, Guid streamId)
    {
        using var scope = host.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<IDocumentStore>();
        using var session = store.LightweightSession();
        var stream = await session.Events.FetchStreamAsync(streamId, token: TestContext.Current.CancellationToken).ConfigureAwait(false);

        return stream.Select(streamEvent => streamEvent.Data.GetType().Name).ToList();
    }

    private static async Task<List<ParallelWriter>> LoadParallelWritersAsync(IHost host, Guid landingId)
    {
        using var scope = host.Services.CreateScope();
        var landingRepository = scope.ServiceProvider.GetRequiredService<ILandingRepository>();
        var timeProvider = scope.ServiceProvider.GetRequiredService<TimeProvider>();
        var writers = new List<ParallelWriter>();
        for (int index = 0; index < ParallelWriters; index++)
        {
            var landing = await landingRepository.LoadAsync(LandingId.FromGuid(landingId), TestContext.Current.CancellationToken).ConfigureAwait(false);
            landing.ShouldNotBeNull();
            landing.IsSealed.ShouldBeFalse();
            landing.Version.ShouldBe(1);
            long expectedVersion = landing.Version;
            landing.Seal("officer-1", timeProvider.GetUtcNow()).ShouldBeOfType<Result>();

            var declaration = LotDeclaration.TryCreate(Species.All[index].Code, "A", 10m + index, 20000L + index).Value;
            var lot = Lot.Register(
                LotId.FromGuid(Guid.NewGuid()),
                LandingId.FromGuid(landingId),
                declaration.Species,
                declaration.Weight,
                declaration.ReservePricePerKg,
                "officer-1",
                timeProvider.GetUtcNow()).Value;
            lot.AssignGrade(declaration.Grade, "officer-1", timeProvider.GetUtcNow()).ShouldBeOfType<Result>();
            writers.Add(new ParallelWriter(lot, landing, expectedVersion));
        }

        return writers;
    }

    private static async Task<List<LotOutcome>> AppendInParallelAsync(IHost host, List<ParallelWriter> writers)
    {
        var tasks = writers
            .Select(writer => Task.Run(() => AppendOutcomeAsync(host, writer)))
            .ToArray();

        return (await Task.WhenAll(tasks).ConfigureAwait(false)).ToList();
    }

    private static async Task<LotOutcome> AppendOutcomeAsync(IHost host, ParallelWriter writer)
    {
        using var scope = host.Services.CreateScope();
        var lotRepository = scope.ServiceProvider.GetRequiredService<ILotRepository>();
        try
        {
            var result = await lotRepository.AppendNewLotAsync(
                writer.Lot,
                writer.LandingToSeal,
                writer.ExpectedLandingVersion,
                TestContext.Current.CancellationToken).ConfigureAwait(false);
            return new LotOutcome(writer.Lot.Id.Value, result.IsSuccess ? null : result.Errors[0].Code, null);
        } catch (Exception exception)
        {
            return new LotOutcome(writer.Lot.Id.Value, null, exception.GetType().FullName);
        }
    }

    private sealed record ParallelWriter(Lot Lot, TideBid.Landing.Domain.Landings.Landing LandingToSeal, long ExpectedLandingVersion);

    private sealed record LotOutcome(Guid LotId, string? ResultCode, string? Exception);
}
