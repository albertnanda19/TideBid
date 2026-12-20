using System.Diagnostics.CodeAnalysis;
using System.Text;
using Marten;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Primitives;
using Shouldly;
using TideBid.Landing.Domain.Landings;
using TideBid.Landing.Infrastructure;

namespace TideBid.UnitTests.Landing;

[SuppressMessage("Naming", "CA1707:Identifiers should not contain underscores", Justification = "Test names follow the Method_State_Expected convention required by the project testing rules.")]
[Trait("Category", "Landing")]
[Trait("Requirement", "FR-01")]
public sealed class LandingEventSerializationTests
{
    private static readonly LandingId _id = LandingId.FromGuid(Guid.Parse("01890f3a-7c2d-7e1a-9b3c-1234567890ab"));

    private static readonly DateTimeOffset _landedAtUtc = new(2026, 1, 2, 3, 0, 0, TimeSpan.Zero);

    private static readonly DateTimeOffset _recordedAtUtc = new(2026, 1, 2, 4, 0, 0, TimeSpan.Zero);

    private static readonly DateTimeOffset _correctedAtUtc = new(2026, 1, 2, 5, 0, 0, TimeSpan.Zero);

    [Fact]
    public Task LandingRecorded_WithMartenSerializer_SerializesToLockedPayloadShape()
    {
        using var store = CreateStore();
        string json = store.Options.Serializer().ToJson(CreateRecorded());

        return Verify(json);
    }

    [Fact]
    public Task LandingCorrected_WithMartenSerializer_SerializesToLockedPayloadShape()
    {
        using var store = CreateStore();
        string json = store.Options.Serializer().ToJson(CreateCorrected());

        return Verify(json);
    }

    [Fact]
    public Task LandingSealed_WithMartenSerializer_SerializesToLockedPayloadShape()
    {
        using var store = CreateStore();
        string json = store.Options.Serializer().ToJson(CreateSealed());

        return Verify(json);
    }

    [Fact]
    public void LandingEvents_WithMartenSerializer_RoundTripToEqualEvents()
    {
        using var store = CreateStore();
        var serializer = store.Options.Serializer();

        var recorded = RoundTrip<LandingRecorded>(serializer, CreateRecorded());
        var corrected = RoundTrip<LandingCorrected>(serializer, CreateCorrected());
        var sealedEvent = RoundTrip<LandingSealed>(serializer, CreateSealed());

        recorded.ShouldBe(CreateRecorded());
        corrected.ShouldBe(CreateCorrected());
        sealedEvent.ShouldBe(CreateSealed());
        recorded.LandingId.ShouldBe(_id);
        corrected.LandedAtUtc.Offset.ShouldBe(TimeSpan.Zero);
    }

    [Fact]
    public void AddLandingModule_WithSharedStore_RegistersAllLandingEventTypes()
    {
        using var store = CreateStore();
        var events = (Marten.Events.EventGraph)store.Options.Events;

        events.TypeForDotNetName(typeof(LandingRecorded).FullName!).ShouldBe(typeof(LandingRecorded));
        events.TypeForDotNetName(typeof(LandingCorrected).FullName!).ShouldBe(typeof(LandingCorrected));
        events.TypeForDotNetName(typeof(LandingSealed).FullName!).ShouldBe(typeof(LandingSealed));
    }

    private static LandingRecorded CreateRecorded()
    {
        return new LandingRecorded(_id, "KM Sinar", "REG-001", "Budi", "571", _landedAtUtc, _recordedAtUtc, "officer-1");
    }

    private static LandingCorrected CreateCorrected()
    {
        return new LandingCorrected(_id, "KM Baru", "REG-002", "Andi", "712", _landedAtUtc, _correctedAtUtc, "officer-2");
    }

    private static LandingSealed CreateSealed()
    {
        return new LandingSealed(_id, _correctedAtUtc, "auctioneer-1");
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
        services.AddMarten(options => options.Connection("Host=localhost;Port=5432;Database=tidebid;Username=landing-test;Password=landing-test"));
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
