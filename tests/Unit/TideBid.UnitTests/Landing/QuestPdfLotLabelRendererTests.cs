using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Shouldly;
using TideBid.BuildingBlocks.Results;
using TideBid.Landing.Application.GetLotLabel;
using TideBid.Landing.Infrastructure;

namespace TideBid.UnitTests.Landing;

[SuppressMessage("Naming", "CA1707:Identifiers should not contain underscores", Justification = "Test names follow the Method_State_Expected convention required by the project testing rules.")]
[Trait("Category", "Landing")]
[Trait("Requirement", "FR-02")]
public sealed class QuestPdfLotLabelRendererTests
{
    private const double ExpectedWidthPoints = 283.46;
    private const double ExpectedHeightPoints = 198.43;
    private const double PageSizeTolerancePoints = 1.0;

    private static readonly Guid _lotId = Guid.Parse("01890f3a-7c2d-7e1a-9b3c-1234567890ab");

    private static readonly DateTimeOffset _landedAtUtc = new(2026, 1, 2, 3, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task RenderAsync_WithValidHttpsBaseUrl_ReturnsSinglePagePdfOfLabelSize()
    {
        var renderer = new QuestPdfLotLabelRenderer(new PublicWebOptions("https://example.org"));

        var result = await renderer.RenderAsync(CreateLabel("KM Sinar Bahari", "GT-571-001"), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        AssertSingleLabelPage(result.Value);
    }

    [Fact]
    public async Task RenderAsync_WithTrailingSlashBaseUrl_ReturnsPdf()
    {
        var renderer = new QuestPdfLotLabelRenderer(new PublicWebOptions("https://example.org/"));

        var result = await renderer.RenderAsync(CreateLabel("KM Sinar Bahari", "GT-571-001"), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        AssertSingleLabelPage(result.Value);
    }

    [Fact]
    public async Task RenderAsync_WithHttpBaseUrlAndBasePath_ReturnsPdf()
    {
        var renderer = new QuestPdfLotLabelRenderer(new PublicWebOptions("http://localhost:5034/app"));

        var result = await renderer.RenderAsync(CreateLabel("KM Sinar Bahari", "GT-571-001"), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        AssertSingleLabelPage(result.Value);
    }

    [Fact]
    public async Task RenderAsync_WithLongestVesselNameAndRegistration_ReturnsSinglePagePdfOfLabelSize()
    {
        var renderer = new QuestPdfLotLabelRenderer(new PublicWebOptions("https://example.org"));
        var label = new LotLabel(
            _lotId,
            "COM",
            "Narrow-Barred Spanish Mackerel",
            "Scomberomorus commerson",
            "C",
            10000m,
            _landedAtUtc,
            new string('A', 100),
            new string('9', 50));

        var result = await renderer.RenderAsync(label, CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        AssertSingleLabelPage(result.Value);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task RenderAsync_WithMissingBaseUrl_ReturnsConfigurationFailure(string? baseAddress)
    {
        var renderer = new QuestPdfLotLabelRenderer(new PublicWebOptions(baseAddress));

        var result = await renderer.RenderAsync(CreateLabel("KM Sinar Bahari", "GT-571-001"), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Errors[0].Code.ShouldBe(LotLabelErrorCodes.BaseUrlInvalid);
        result.Errors[0].Type.ShouldBe(ErrorType.Failure);
        result.Errors[0].Message.ShouldContain("PublicWeb:BaseUrl");
    }

    [Theory]
    [InlineData("localhost:5034")]
    [InlineData("ftp://example.org")]
    [InlineData("://example.org")]
    [InlineData("/qr")]
    public async Task RenderAsync_WithInvalidBaseUrl_ReturnsConfigurationFailure(string baseAddress)
    {
        var renderer = new QuestPdfLotLabelRenderer(new PublicWebOptions(baseAddress));

        var result = await renderer.RenderAsync(CreateLabel("KM Sinar Bahari", "GT-571-001"), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Errors[0].Code.ShouldBe(LotLabelErrorCodes.BaseUrlInvalid);
        result.Errors[0].Type.ShouldBe(ErrorType.Failure);
        result.Errors[0].Message.ShouldContain("PublicWeb:BaseUrl");
    }

    private static LotLabel CreateLabel(string vesselName, string vesselRegistrationNumber)
    {
        return new LotLabel(
            _lotId,
            "SKJ",
            "Skipjack Tuna",
            "Katsuwonus pelamis",
            "A",
            25.50m,
            _landedAtUtc,
            vesselName,
            vesselRegistrationNumber);
    }

    private static void AssertSingleLabelPage(byte[] pdf)
    {
        Encoding.Latin1.GetString(pdf).ShouldStartWith("%PDF-");
        string text = Encoding.Latin1.GetString(pdf);
        Regex.Count(text, @"/Type\s*/Page(?!s)").ShouldBe(1);
        var mediaBox = Regex.Match(text, @"/MediaBox\s*\[\s*0\s+0\s+([\d.]+)\s+([\d.]+)\s*\]");
        mediaBox.Success.ShouldBeTrue();
        double width = double.Parse(mediaBox.Groups[1].Value, CultureInfo.InvariantCulture);
        double height = double.Parse(mediaBox.Groups[2].Value, CultureInfo.InvariantCulture);
        Math.Abs(width - ExpectedWidthPoints).ShouldBeLessThan(PageSizeTolerancePoints);
        Math.Abs(height - ExpectedHeightPoints).ShouldBeLessThan(PageSizeTolerancePoints);
    }
}
