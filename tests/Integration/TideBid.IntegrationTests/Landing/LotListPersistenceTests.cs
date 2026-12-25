using System.Diagnostics.CodeAnalysis;
using JasperFx;
using Marten;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Shouldly;
using TideBid.BuildingBlocks.Results;
using TideBid.Landing.Application.Lots;
using TideBid.Landing.Contracts.Lots;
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
public sealed class LotListPersistenceTests
{
    private const string ConnectionEnvironmentVariable = "TIDEBID_TEST_POSTGRESQL_CONNECTION";

    private static readonly DateTimeOffset _landedAtUtc = new(2026, 1, 1, 22, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Rebuild_WithPreExistingStreams_ProjectsOldLotsAndIndexesNewLotsInline()
    {
        string connectionString = RequireConnectionString();
        string suffix = Guid.NewGuid().ToString("N")[..8];
        string eventsSchema = $"events_{suffix}";
        string landingSchema = $"landing_{suffix}";
        string wolverineSchema = $"wolverine_{suffix}";
        var landingId = Guid.NewGuid();
        var oldLots = new[]
        {
            (LotId: Guid.NewGuid(), SpeciesCode: "SKJ", Grade: "A", CreatedAtUtc: new DateTimeOffset(2026, 1, 2, 1, 0, 0, TimeSpan.Zero)),
            (LotId: Guid.NewGuid(), SpeciesCode: "YFT", Grade: "B", CreatedAtUtc: new DateTimeOffset(2026, 1, 2, 2, 0, 0, TimeSpan.Zero)),
            (LotId: Guid.NewGuid(), SpeciesCode: "BET", Grade: "C", CreatedAtUtc: new DateTimeOffset(2026, 1, 2, 3, 0, 0, TimeSpan.Zero))
        };
        await SeedOldStreamsAsync(connectionString, eventsSchema, landingId, oldLots);

        using var host = CreateHost(connectionString, eventsSchema, landingSchema, wolverineSchema);
        await host.StartAsync(TestContext.Current.CancellationToken);
        try
        {
            var beforeRebuild = await ListAsync(host, 1, 20, descending: true, status: null);
            beforeRebuild.TotalCount.ShouldBe(0);

            var store = host.Services.GetRequiredService<IDocumentStore>();
            using var daemon = await store.BuildProjectionDaemonAsync();
            await daemon.RebuildProjectionAsync<LotListProjection>(TestContext.Current.CancellationToken);
            await daemon.RebuildProjectionAsync<LandingSummaryProjection>(TestContext.Current.CancellationToken);

            var rebuilt = await ListAsync(host, 1, 20, descending: true, status: null);
            rebuilt.TotalCount.ShouldBe(3);
            rebuilt.Items[0].SpeciesCode.ShouldBe("BET");
            rebuilt.Items[1].SpeciesCode.ShouldBe("YFT");
            rebuilt.Items[2].SpeciesCode.ShouldBe("SKJ");
            var oldest = rebuilt.Items[2];
            oldest.LotId.ShouldBe(oldLots[0].LotId);
            oldest.LandingId.ShouldBe(landingId);
            oldest.Grade.ShouldBe("A");
            oldest.WeightKg.ShouldBe(10m);
            oldest.ReservePricePerKgRupiah.ShouldBe(20000L);
            oldest.Version.ShouldBe(2L);
            oldest.Status.ShouldBe(LotListStatus.Available);
            oldest.VesselName.ShouldBe("KM Lama");
            oldest.CatchZoneCode.ShouldBe("571");
            oldest.LandedAtUtc.ShouldBe(_landedAtUtc);

            var secondPage = await ListAsync(host, 2, 2, descending: true, status: null);
            secondPage.TotalCount.ShouldBe(3);
            secondPage.Items.Single().SpeciesCode.ShouldBe("SKJ");

            var ascending = await ListAsync(host, 1, 20, descending: false, status: null);
            ascending.Items[0].SpeciesCode.ShouldBe("SKJ");
            ascending.Items[1].SpeciesCode.ShouldBe("YFT");
            ascending.Items[2].SpeciesCode.ShouldBe("BET");

            var scheduled = await ListAsync(host, 1, 20, descending: true, LotListStatus.Scheduled);
            scheduled.TotalCount.ShouldBe(0);

            var created = await CreateLotViaBusAsync(host, landingId);
            created.IsSuccess.ShouldBeTrue();

            var afterInlineCreate = await ListAsync(host, 1, 20, descending: true, LotListStatus.Available);
            afterInlineCreate.TotalCount.ShouldBe(4);
            afterInlineCreate.Items[0].LotId.ShouldBe(created.Value.LotId);
            afterInlineCreate.Items[0].VesselName.ShouldBe("KM Lama");

            await store.Advanced.Clean.DeleteAllEventDataAsync(TestContext.Current.CancellationToken);
            await store.Advanced.Clean.DeleteDocumentsByTypeAsync(typeof(LotListItem), TestContext.Current.CancellationToken);
            await store.Advanced.Clean.DeleteDocumentsByTypeAsync(typeof(LandingSummary), TestContext.Current.CancellationToken);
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

    private static async Task SeedOldStreamsAsync(
        string connectionString,
        string eventsSchema,
        Guid landingId,
        (Guid LotId, string SpeciesCode, string Grade, DateTimeOffset CreatedAtUtc)[] oldLots)
    {
        using var store = DocumentStore.For(options =>
        {
            options.Connection(connectionString);
            options.AutoCreateSchemaObjects = AutoCreate.All;
            options.Events.DatabaseSchemaName = eventsSchema;
            options.Events.AddEventType<LandingRecorded>();
            options.Events.AddEventType<LandingCorrected>();
            options.Events.AddEventType<LandingSealed>();
            options.Events.AddEventType<LotRegistered>();
            options.Events.AddEventType<LotGraded>();
        });
        using var session = store.LightweightSession();
        var typedLandingId = LandingId.FromGuid(landingId);
        session.Events.StartStream(
            landingId,
            new LandingRecorded(typedLandingId, "KM Lama", "REG-OLD", "Budi", "571", _landedAtUtc, _landedAtUtc, "officer-1"),
            new LandingSealed(typedLandingId, _landedAtUtc, "officer-1"));
        foreach (var oldLot in oldLots)
        {
            var typedLotId = LotId.FromGuid(oldLot.LotId);
            session.Events.StartStream(
                oldLot.LotId,
                new LotRegistered(typedLotId, typedLandingId, oldLot.SpeciesCode, 10m, 20000L, oldLot.CreatedAtUtc, "officer-1"),
                new LotGraded(typedLotId, oldLot.Grade, oldLot.CreatedAtUtc, "officer-1"));
        }

        await session.SaveChangesAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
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
                });
            })
            .UseWolverine(options =>
            {
                options.Policies.AutoApplyTransactions();
            })
            .Build();
    }

    private static async Task<LotListPage> ListAsync(IHost host, int page, int pageSize, bool descending, string? status)
    {
        using var scope = host.Services.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<ILotListRepository>();
        return await repository.ListAsync(page, pageSize, descending, status, TestContext.Current.CancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result<LotResponse>> CreateLotViaBusAsync(IHost host, Guid landingId)
    {
        using var scope = host.Services.CreateScope();
        var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
        var command = new CreateLotCommand(landingId, "COM", "A", 5m, 10000L, "officer-1");
        return await bus.InvokeAsync<Result<LotResponse>>(command, TestContext.Current.CancellationToken).ConfigureAwait(false);
    }
}
