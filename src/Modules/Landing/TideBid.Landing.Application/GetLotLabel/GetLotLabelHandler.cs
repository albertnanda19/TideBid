using TideBid.BuildingBlocks.Results;
using TideBid.Landing.Application.Landings;
using TideBid.Landing.Application.Lots;
using TideBid.Landing.Contracts.Lots;
using TideBid.Landing.Domain.Lots;

namespace TideBid.Landing.Application.GetLotLabel;

public sealed class GetLotLabelHandler
{
    private const string PdfContentType = "application/pdf";

    private readonly ILotRepository _lotRepository;
    private readonly ILandingRepository _landingRepository;
    private readonly ILotLabelRenderer _renderer;

    public GetLotLabelHandler(
        ILotRepository lotRepository,
        ILandingRepository landingRepository,
        ILotLabelRenderer renderer)
    {
        _lotRepository = lotRepository;
        _landingRepository = landingRepository;
        _renderer = renderer;
    }

    public async Task<Result<LotLabelResponse>> HandleAsync(GetLotLabelQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (query.LotId == Guid.Empty)
        {
            return Result<LotLabelResponse>.Failure(Error.Validation(
                LotErrorCodes.IdRequired,
                "Lot id is required."));
        }

        var lot = await _lotRepository.LoadAsync(LotId.FromGuid(query.LotId), cancellationToken).ConfigureAwait(false);
        if (lot is null)
        {
            return Result<LotLabelResponse>.Failure(Error.NotFound(
                LotErrorCodes.NotFound,
                "Lot was not found."));
        }

        var landing = await _landingRepository.LoadAsync(lot.LandingId, cancellationToken).ConfigureAwait(false);
        if (landing is null)
        {
            return Result<LotLabelResponse>.Failure(Error.NotFound(
                LotErrorCodes.LandingNotFound,
                "Landing was not found."));
        }

        var label = new LotLabel(
            lot.Id.Value,
            lot.Species.Code,
            lot.Species.EnglishName,
            lot.Species.ScientificName,
            lot.Grade?.Value.ToString() ?? "-",
            lot.Weight.Kilograms,
            landing.LandedAt.Value,
            landing.Vessel.Name,
            landing.Vessel.RegistrationNumber);
        var rendered = await _renderer.RenderAsync(label, cancellationToken).ConfigureAwait(false);
        if (rendered.IsFailure)
        {
            return Result<LotLabelResponse>.Failure(rendered.Errors);
        }

        return Result<LotLabelResponse>.Success(new LotLabelResponse(
            rendered.Value,
            PdfContentType,
            $"lot-{query.LotId}-label.pdf"));
    }
}
