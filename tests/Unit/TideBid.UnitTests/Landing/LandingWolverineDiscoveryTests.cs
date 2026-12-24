using System.Diagnostics.CodeAnalysis;
using Marten;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Primitives;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using Shouldly;
using TideBid.BuildingBlocks.Domain;
using TideBid.BuildingBlocks.Results;
using TideBid.Landing.Application.Landings;
using TideBid.Landing.Application.SealLanding;
using TideBid.Landing.Contracts.Landings;
using TideBid.Landing.Domain.Landings;
using TideBid.Landing.Infrastructure;
using Wolverine;
using LandingAggregate = TideBid.Landing.Domain.Landings.Landing;

namespace TideBid.UnitTests.Landing;

[SuppressMessage("Naming", "CA1707:Identifiers should not contain underscores", Justification = "Test names follow the Method_State_Expected convention required by the project testing rules.")]
[Trait("Category", "Landing")]
[Trait("Requirement", "FR-01")]
public sealed class LandingWolverineDiscoveryTests
{
    private static readonly DateTimeOffset _now = new(2026, 1, 2, 4, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task InvokeAsync_WithRecordAndGetCommands_ExecutesHandlersDiscoveredThroughModuleExtension()
    {
        var repository = Substitute.For<ILandingRepository>();
        repository.AppendAsync(Arg.Any<LandingId>(), Arg.Any<long>(), Arg.Any<IReadOnlyList<IDomainEvent>>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                long expected = call.ArgAt<long>(1);
                var events = call.ArgAt<IReadOnlyList<IDomainEvent>>(2);
                return Result<long>.Success(expected + events.Count);
            });
        repository.LoadAsync(Arg.Any<LandingId>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<LandingAggregate?>(null));

        using var host = Host.CreateDefaultBuilder()
            .UseEnvironment("Development")
            .ConfigureServices(services =>
            {
                services.AddSingleton<TimeProvider>(new FakeTimeProvider(_now));
                services.AddScoped<IDocumentSession>(_ => Substitute.For<IDocumentSession>());
                services.AddLandingModule(new StubConfig());
                services.AddSingleton(repository);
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
            var command = new RecordLandingCommand("KM Sinar", "REG-001", "Budi", "571", "2026-01-02T03:00:00Z", "officer-1");

            var result = await bus.InvokeAsync<Result<LandingResponse>>(command, TestContext.Current.CancellationToken);

            result.IsSuccess.ShouldBeTrue();
            result.Value.IsSealed.ShouldBeFalse();
            result.Value.Version.ShouldBe(1);
            await repository.Received(1).AppendAsync(
                Arg.Any<LandingId>(),
                0,
                Arg.Is<IReadOnlyList<IDomainEvent>>(events => events.Count == 1 && events[0] is LandingRecorded),
                Arg.Any<CancellationToken>());

            var missing = await bus.InvokeAsync<Result<LandingResponse>>(
                new GetLandingQuery(Guid.Parse("01890f3a-7c2d-7e1a-9b3c-1234567890ab")), TestContext.Current.CancellationToken);

            missing.IsFailure.ShouldBeTrue();
            missing.Errors[0].Code.ShouldBe(LandingErrorCodes.NotFound);
        } finally
        {
            await host.StopAsync(TestContext.Current.CancellationToken);
        }
    }

    [Fact]
    public async Task InvokeAsync_WithProductionLandingRegistration_FormsHandlersWithoutServiceLocation()
    {
        using var host = Host.CreateDefaultBuilder()
            .UseEnvironment("Development")
            .ConfigureServices(services =>
            {
                services.AddSingleton<TimeProvider>(new FakeTimeProvider(_now));
                services.AddSingleton<IDocumentSession>(Substitute.For<IDocumentSession>());
                services.AddLandingModule(new StubConfig());
            })
            .UseWolverine(options =>
            {
            })
            .Build();
        await host.StartAsync(TestContext.Current.CancellationToken);
        try
        {
            using var scope = host.Services.CreateScope();
            scope.ServiceProvider.GetRequiredService<ILandingRepository>().ShouldBeOfType<MartenLandingRepository>();

            var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();

            var record = await bus.InvokeAsync<Result<LandingResponse>>(
                new RecordLandingCommand(null, null, null, null, null, null), TestContext.Current.CancellationToken);
            record.IsFailure.ShouldBeTrue();

            var correct = await bus.InvokeAsync<Result<LandingResponse>>(
                new CorrectLandingCommand(Guid.Empty, null, null, null, null, null, null, 0), TestContext.Current.CancellationToken);
            correct.IsFailure.ShouldBeTrue();

            var get = await bus.InvokeAsync<Result<LandingResponse>>(
                new GetLandingQuery(Guid.Empty), TestContext.Current.CancellationToken);
            get.IsFailure.ShouldBeTrue();
            get.Errors[0].Code.ShouldBe(LandingErrorCodes.IdRequired);

            var seal = await bus.InvokeAsync<Result<LandingResponse>>(
                new SealLandingCommand(LandingId.FromGuid(Guid.Empty), "officer-1"), TestContext.Current.CancellationToken);
            seal.IsFailure.ShouldBeTrue();
            seal.Errors[0].Code.ShouldBe(LandingErrorCodes.IdRequired);
        } finally
        {
            await host.StopAsync(TestContext.Current.CancellationToken);
        }
    }

    private sealed class StubConfig : IConfiguration
    {
        public string? this[string key]
        {
            get => null;
            set { }
        }

        public IEnumerable<IConfigurationSection> GetChildren() => [];

        public IChangeToken GetReloadToken() => new StubToken();

        public IConfigurationSection GetSection(string key) => new StubSection(key);

        private sealed class StubSection(string key) : IConfigurationSection
        {
            public string? this[string key]
            {
                get => null;
                set { }
            }

            public string Key => key;

            public string Path => key;

            public string? Value { get; set; }

            public IEnumerable<IConfigurationSection> GetChildren() => [];

            public IChangeToken GetReloadToken() => new StubToken();

            public IConfigurationSection GetSection(string path) => new StubSection(path);
        }

        private sealed class StubToken : IChangeToken
        {
            public bool HasChanged => false;

            public bool ActiveChangeCallbacks => false;

            public IDisposable RegisterChangeCallback(Action<object?> callback, object? state) => new StubDisposable();

            private sealed class StubDisposable : IDisposable
            {
                public void Dispose()
                {
                }
            }
        }
    }
}
