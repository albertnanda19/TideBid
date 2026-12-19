using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using Microsoft.Extensions.Time.Testing;
using Shouldly;
using TideBid.BuildingBlocks.StronglyTypedIds;

namespace TideBid.UnitTests.BuildingBlocks;

[SuppressMessage("Naming", "CA1707:Identifiers should not contain underscores", Justification = "Test names follow the Method_State_Expected convention required by the project testing rules.")]
[Trait("Category", "BuildingBlocks")]
public sealed class StronglyTypedIdTests
{
    private static readonly DateTimeOffset _fixedNow = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Create_WithFakeTimeProvider_CreatesVersion7Id()
    {
        var timeProvider = new FakeTimeProvider(_fixedNow);

        var id = WidgetId.Create(timeProvider);

        id.Value.ShouldNotBe(Guid.Empty);
        id.Value.ToString()[14].ShouldBe('7');
    }

    [Fact]
    public void Create_WhenTimeProviderIsNull_ThrowsArgumentNullException()
    {
        Should.Throw<ArgumentNullException>(() => WidgetId.Create(null!));
    }

    [Fact]
    public void Create_AfterTimeAdvances_CreatesDifferentId()
    {
        var timeProvider = new FakeTimeProvider(_fixedNow);
        var first = WidgetId.Create(timeProvider);

        timeProvider.Advance(TimeSpan.FromDays(1));
        var second = WidgetId.Create(timeProvider);

        second.ShouldNotBe(first);
        second.Value.ToString()[14].ShouldBe('7');
    }

    [Fact]
    public void Parse_WithValidGuid_ReturnsSameId()
    {
        var guid = Guid.NewGuid();

        var id = WidgetId.Parse(guid.ToString());

        id.Value.ShouldBe(guid);
    }

    [Fact]
    public void Parse_WithInvalidValue_ThrowsFormatException()
    {
        Should.Throw<FormatException>(() => WidgetId.Parse("not-a-guid"));
    }

    [Fact]
    public void TryParse_WithInvalidValue_ReturnsFalseAndEmptyId()
    {
        bool parsed = WidgetId.TryParse("not-a-guid", out var id);

        parsed.ShouldBeFalse();
        id.Value.ShouldBe(Guid.Empty);
    }

    [Fact]
    public void TryParse_WithValidGuid_ReturnsTrueAndId()
    {
        var guid = Guid.NewGuid();

        bool parsed = WidgetId.TryParse(guid.ToString(), out var id);

        parsed.ShouldBeTrue();
        id.Value.ShouldBe(guid);
    }

    [Fact]
    public void Empty_HasEmptyGuid()
    {
        WidgetId.Empty.Value.ShouldBe(Guid.Empty);
    }

    [Fact]
    public void Equality_WithSameGuid_ReturnsEqualIds()
    {
        var guid = Guid.NewGuid();

        WidgetId.FromGuid(guid).ShouldBe(WidgetId.FromGuid(guid));
        WidgetId.FromGuid(guid).ShouldNotBe(WidgetId.FromGuid(Guid.NewGuid()));
    }

    [Fact]
    public void Serialize_WithConverter_WritesPlainGuidString()
    {
        var guid = Guid.NewGuid();

        string json = JsonSerializer.Serialize(WidgetId.FromGuid(guid), JsonOptions);

        json.ShouldBe($"\"{guid}\"");
    }

    [Fact]
    public void Deserialize_WithConverter_RoundTripsId()
    {
        var guid = Guid.NewGuid();
        string json = $"\"{guid}\"";

        var id = JsonSerializer.Deserialize<WidgetId>(json, JsonOptions);

        id.Value.ShouldBe(guid);
    }

    [Fact]
    public void Deserialize_WithInvalidValue_ThrowsJsonException()
    {
        Should.Throw<JsonException>(() => JsonSerializer.Deserialize<WidgetId>("\"not-a-guid\"", JsonOptions));
    }

    private static JsonSerializerOptions JsonOptions { get; } = CreateJsonOptions();

    private static JsonSerializerOptions CreateJsonOptions()
    {
        var options = new JsonSerializerOptions();
        options.Converters.Add(new StronglyTypedIdJsonConverter<WidgetId>());
        return options;
    }
}
