using System.Globalization;
using QRCoder;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using TideBid.BuildingBlocks.Results;
using TideBid.Landing.Application.GetLotLabel;

namespace TideBid.Landing.Infrastructure;

public sealed class QuestPdfLotLabelRenderer : ILotLabelRenderer
{
    private const int QrPixelsPerModule = 20;

    private readonly PublicWebOptions _options;

    static QuestPdfLotLabelRenderer()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public QuestPdfLotLabelRenderer(PublicWebOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        _options = options;
    }

    public Task<Result<byte[]>> RenderAsync(LotLabel label, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(label);
        cancellationToken.ThrowIfCancellationRequested();

        var baseUrl = ValidateBaseUrl(_options.BaseAddress);
        if (baseUrl.IsFailure)
        {
            return Task.FromResult(Result<byte[]>.Failure(baseUrl.Errors));
        }

        string qrUrl = $"{baseUrl.Value}/qr/{label.LotId}";
        byte[] qrPng = PngByteQRCodeHelper.GetQRCode(qrUrl, QRCodeGenerator.ECCLevel.Q, QrPixelsPerModule);
        byte[] pdf = Document.Create(container => Compose(container, label, qrPng)).GeneratePdf();
        return Task.FromResult(Result<byte[]>.Success(pdf));
    }

    private static Result<string> ValidateBaseUrl(string? baseUrl)
    {
        if (string.IsNullOrWhiteSpace(baseUrl))
        {
            return Result<string>.Failure(Error.Failure(
                LotLabelErrorCodes.BaseUrlInvalid,
                "PublicWeb:BaseUrl is not configured. Configure PublicWeb:BaseUrl with the public web base URL."));
        }

        if (!Uri.TryCreate(baseUrl.Trim(), UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
            || string.IsNullOrEmpty(uri.Host))
        {
            return Result<string>.Failure(Error.Failure(
                LotLabelErrorCodes.BaseUrlInvalid,
                "PublicWeb:BaseUrl must be an absolute http or https URL."));
        }

        return Result<string>.Success(uri.ToString().TrimEnd('/'));
    }

    private static void Compose(IDocumentContainer container, LotLabel label, byte[] qrPng)
    {
        container.Page(page =>
        {
            page.Size(100, 70, Unit.Millimetre);
            page.Margin(4, Unit.Millimetre);
            page.PageColor(Colors.White);
            page.DefaultTextStyle(style => style.FontSize(8.5f));
            page.Content().Row(row =>
            {
                row.Spacing(3, Unit.Millimetre);
                row.ConstantItem(32, Unit.Millimetre).Image(qrPng);
                row.RelativeItem().Column(column =>
                {
                    column.Spacing(0.6f, Unit.Millimetre);
                    column.Item().Text(label.LotId.ToString()).SemiBold().FontSize(7.5f).BreakAnywhere();
                    column.Item().Text($"{label.SpeciesCode} - {label.SpeciesEnglishName}").SemiBold();
                    column.Item().Text(label.SpeciesScientificName).Italic().FontSize(7.5f);
                    column.Item().Text($"Grade {label.Grade}");
                    column.Item().Text($"Weight {label.WeightKg.ToString("0.00", CultureInfo.InvariantCulture)} kg");
                    column.Item().Text($"Landed {label.LandedAtUtc.ToString("yyyy-MM-ddTHH:mm:sszzz", CultureInfo.InvariantCulture)}").FontSize(8);
                    column.Item().Text(label.VesselName).SemiBold().FontSize(8).BreakAnywhere();
                    column.Item().Text(label.VesselRegistrationNumber).FontSize(8).BreakAnywhere();
                });
            });
        });
    }
}
