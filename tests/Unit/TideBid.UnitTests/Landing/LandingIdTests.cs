using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Time.Testing;
using Shouldly;
using TideBid.Landing.Domain.Landings;

namespace TideBid.UnitTests.Landing;

[SuppressMessage("Naming", "CA1707:Identifiers should not contain underscores", Justification = "Test names follow the Method_State_Expected convention required by the project testing rules.")]
[Trait("Category", "Landing")]
[Trait("Requirement", "FR-01")]
public sealed class LandingIdTests
{
    [Fact]
    public void Create_WithFakeTimeProvider_CreatesVersion7Id()
    {
        var timeProvider = new FakeTimeProvider(new DateTimeOffset(2026, 1, 2, 4, 0, 0, TimeSpan.Zero));

        var id = LandingId.Create(timeProvider);

        id.Value.ShouldNotBe(Guid.Empty);
        id.Value.ToString()[14].ShouldBe('7');
        id.ToString().ShouldBe(id.Value.ToString());
    }

    [Fact]
    public void Parse_WithValidGuidString_ReturnsSameId()
    {
        var guid = Guid.Parse("01890f3a-7c2d-7e1a-9b3c-1234567890ab");

        LandingId.Parse(guid.ToString()).Value.ShouldBe(guid);
    }

    [Fact]
    public void Parse_WithInvalidValue_ThrowsFormatException()
    {
        Should.Throw<FormatException>(() => LandingId.Parse("not-a-guid"));
    }

    [Fact]
    public void TryParse_WithInvalidValue_ReturnsFalseAndEmptyId()
    {
        bool parsed = LandingId.TryParse("not-a-guid", out var id);

        parsed.ShouldBeFalse();
        id.ShouldBe(LandingId.Empty);
    }

    [Fact]
    public void TryParse_WithValidGuidString_ReturnsTrueAndId()
    {
        var guid = Guid.Parse("01890f3a-7c2d-7e1a-9b3c-1234567890ab");

        bool parsed = LandingId.TryParse(guid.ToString(), out var id);

        parsed.ShouldBeTrue();
        id.Value.ShouldBe(guid);
    }
}
