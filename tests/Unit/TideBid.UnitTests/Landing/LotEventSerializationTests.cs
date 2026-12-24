using System.Diagnostics.CodeAnalysis;
using System.Text;
using Marten;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Primitives;
using Shouldly;
using TideBid.Landing.Domain.Landings;
using TideBid.Landing.Domain.Lots;
using TideBid.Landing.Infrastructure;

namespace TideBid.UnitTests.Landing;

[SuppressMessage("Naming", "CA1707:Identifiers should not contain underscores", Justification = "Test names follow the Method_State_Expected convention required by the project testing rules.")]
[Trait("Category", "Landing")]
[Trait("Requirement", "FR-02")]
public sealed class LotEventSerializationTests
{
    private static readonly LotId _lotId = LotId.FromGuid(Guid.Parse("01890f3a-7c2d-7e1a-9b3c-1234567890ab"));

    private static readonly LandingId _landingId = LandingId.FromGuid(Guid.Parse("01890f3a-7c2d-7e1a-9b3c-1234567890ac"));

    private static readonly DateTimeOffset _createdAtUtc = new(2026, 1, 2, 4, 0, 0, TimeSpan.Zero);

    private static readonly DateTimeOffset _gradedAtUtc = new(2026, 1, 2, 4, 5, 0, TimeSpan.Zero);

    [Fact]
    public Task LotRegistered_WithMartenSerializer_SerializesToLockedPayloadShape()
    {
        using var store = CreateStore();
        string json = store.Options.Serializer().ToJson(CreateRegistered());

        return Verify(json);
    }

    [Fact]
    public Task LotGraded_WithMartenSerializer_SerializesToLockedPayloadShape()
    {
        using var store = CreateStore();
        string json = store.Options.Serializer().ToJson(CreateGraded());

        return Verify(json);
    }

    [Fact]
    public void LotEvents_WithMartenSerializer_RoundTripToEqualEvents()
    {
        using var store = CreateStore();
        var serializer = store.Options.Serializer();

        var registered = RoundTrip<LotRegistered>(serializer, CreateRegistered());
        var graded = RoundTrip<LotGraded>(serializer, CreateGraded());

        registered.ShouldBe(CreateRegistered());
        graded.ShouldBe(CreateGraded());
        registered.LotId.ShouldBe(_lotId);
        registered.LandingId.ShouldBe(_landingId);
        registered.WeightKg.ShouldBe(12.50m);
    }

    [Fact]
    public void AddLandingModule_WithSharedStore_RegistersLotEventTypes()
    {
        using var store = CreateStore();
        var events = (Marten.Events.EventGraph)store.Options.Events;

        events.TypeForDotNetName(typeof(LotRegistered).FullName!).ShouldBe(typeof(LotRegistered));
        events.TypeForDotNetName(typeof(LotGraded).FullName!).ShouldBe(typeof(LotGraded));
    }

    private static LotRegistered CreateRegistered()
    {
        return new LotRegistered(_lotId, _landingId, "SKJ", 12.50m, 30000L, _createdAtUtc, "officer-1");
    }

    private static LotGraded CreateGraded()
    {
        return new LotGraded(_lotId, "A", _gradedAtUtc, "officer-1");
    }

    private static T RoundTrip<T>(ISerializer serializer, T value)
        where T : class
    {
        string json = serializer.ToJson(value);
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(json));
        var result = serializer.FromJson<T>(stream);
        result.ShouldNotBeNull();
        return result;
    }

    private static IDocumentStore CreateStore()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddMarten(options => options.Connection("Host=localhost;Port=5432;Database=tidebid;Username=lot-test;Password=lot-test"));
        services.AddLandingModule(new StubConfig());
        var provider = services.BuildServiceProvider();
        return provider.GetRequiredService<IDocumentStore>();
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
