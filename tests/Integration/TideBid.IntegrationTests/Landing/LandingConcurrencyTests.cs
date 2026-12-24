using System.Diagnostics.CodeAnalysis;
using Marten;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Shouldly;
using TideBid.BuildingBlocks.Results;
using TideBid.Landing.Contracts.Landings;
using TideBid.Landing.Domain.Landings;
using TideBid.Landing.Infrastructure;
using Wolverine;
using Wolverine.Marten;

namespace TideBid.IntegrationTests.Landing;

[SuppressMessage("Naming", "CA1707:Identifiers should not contain underscores", Justification = "Test names follow the Method_State_Expected convention required by the project testing rules.")]
[SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "The test intentionally captures any escaped exception to assert that none escape the write path.")]
[Trait("Category", "Landing")]
[Trait("Requirement", "FR-01")]
public sealed class LandingConcurrencyTests
{
    private const string ConnectionEnvironmentVariable = "TIDEBID_TEST_POSTGRESQL_CONNECTION";

    private const int ParallelWriters = 5;

    private const int Rounds = 10;

    [Fact]
    public async Task CorrectLanding_WithParallelSameExpectedVersion_ExactlyOneSucceedsAndLosersReturnVersionConflict()
    {
        string? connectionString = Environment.GetEnvironmentVariable(ConnectionEnvironmentVariable);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            Assert.Skip($"Environment variable {ConnectionEnvironmentVariable} is not set; copy the AppHost PostgreSQL connection string from the api resource environment to run this infrastructure test.");
            return;
        }

        using var host = CreateHost(connectionString);
        await host.StartAsync(TestContext.Current.CancellationToken);
        try
        {
            for (int round = 1; round <= Rounds; round++)
            {
                var landingId = await RecordLandingAsync(host, round);
                var outcomes = await CorrectLandingInParallelAsync(host, landingId, round);

                outcomes.ShouldAllBe(outcome => outcome.Exception == null, $"Round {round}: an exception escaped the correction/atomic write path.");
                outcomes.Count(outcome => outcome.ResultCode is null).ShouldBe(1, $"Round {round}: exactly one parallel correction must succeed.");
                outcomes.Where(outcome => outcome.ResultCode != null)
                    .ShouldAllBe(outcome => outcome.ResultCode == LandingErrorCodes.VersionConflict, $"Round {round}: every losing correction must return Landing.VersionConflict.");

                int winner = outcomes.FindIndex(outcome => outcome.ResultCode is null);
                var final = await GetLandingAsync(host, landingId);
                final.Version.ShouldBe(2, $"Round {round}: the landing stream must contain exactly the record and one correction.");
                final.LandingId.ShouldBe(landingId);
                final.VesselName.ShouldBe($"KM Race{round}-{winner}", $"Round {round}: the final state must equal the winning correction payload.");
            }
        } finally
        {
            await host.StopAsync(TestContext.Current.CancellationToken);
        }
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

    private static async Task<Guid> RecordLandingAsync(IHost host, int round)
    {
        using var scope = host.Services.CreateScope();
        var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
        var command = new RecordLandingCommand($"KM Race{round}-Base", "REG-1", "Budi", "571", "2026-01-02T03:00:00Z", "officer-1");

        var result = await bus.InvokeAsync<Result<LandingResponse>>(command, TestContext.Current.CancellationToken).ConfigureAwait(false);

        result.IsSuccess.ShouldBeTrue($"Round {round}: recording the landing failed.");
        result.Value.Version.ShouldBe(1);
        return result.Value.LandingId;
    }

    private static async Task<List<CorrectionOutcome>> CorrectLandingInParallelAsync(IHost host, Guid landingId, int round)
    {
        var tasks = Enumerable.Range(0, ParallelWriters)
            .Select(index => Task.Run(() => CorrectLandingAsync(host, landingId, round, index)))
            .ToArray();

        return (await Task.WhenAll(tasks).ConfigureAwait(false)).ToList();
    }

    private static async Task<CorrectionOutcome> CorrectLandingAsync(IHost host, Guid landingId, int round, int index)
    {
        using var scope = host.Services.CreateScope();
        var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
        var command = new CorrectLandingCommand(
            landingId,
            $"KM Race{round}-{index}",
            "REG-1",
            "Budi",
            "571",
            "2026-01-02T03:00:00Z",
            "officer-1",
            1);
        try
        {
            var result = await bus.InvokeAsync<Result<LandingResponse>>(command, TestContext.Current.CancellationToken).ConfigureAwait(false);
            return new CorrectionOutcome(result.IsSuccess ? null : result.Errors[0].Code, null);
        } catch (Exception exception)
        {
            return new CorrectionOutcome(null, exception.GetType().FullName);
        }
    }

    private static async Task<LandingResponse> GetLandingAsync(IHost host, Guid landingId)
    {
        using var scope = host.Services.CreateScope();
        var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();

        var result = await bus.InvokeAsync<Result<LandingResponse>>(new GetLandingQuery(landingId), TestContext.Current.CancellationToken).ConfigureAwait(false);

        result.IsSuccess.ShouldBeTrue();
        return result.Value;
    }

    private sealed record CorrectionOutcome(string? ResultCode, string? Exception);
}
