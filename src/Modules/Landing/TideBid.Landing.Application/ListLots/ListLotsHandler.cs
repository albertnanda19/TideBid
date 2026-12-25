using TideBid.BuildingBlocks.Results;
using TideBid.Landing.Application.Lots;
using TideBid.Landing.Contracts.Lots;
using TideBid.Landing.Domain.Lots;

namespace TideBid.Landing.Application.ListLots;

public sealed class ListLotsHandler
{
    private const int MaxPageSize = 100;

    private const string SortAscending = "createdAtUtc";

    private const string SortDescending = "-createdAtUtc";

    private readonly ILotListRepository _repository;

    public ListLotsHandler(ILotListRepository repository)
    {
        _repository = repository;
    }

    public async Task<Result<LotListResponse>> HandleAsync(GetLotsQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var errors = new List<Error>();
        if (query.Page < 1)
        {
            errors.Add(Error.Validation(LotErrorCodes.PageInvalid, "Page must be at least 1."));
        }

        if (query.PageSize < 1 || query.PageSize > MaxPageSize)
        {
            errors.Add(Error.Validation(LotErrorCodes.PageSizeInvalid, "Page size must be between 1 and 100."));
        }

        bool descending = true;
        string? sort = query.Sort?.Trim();
        if (!string.IsNullOrWhiteSpace(sort))
        {
            if (string.Equals(sort, SortAscending, StringComparison.OrdinalIgnoreCase))
            {
                descending = false;
            } else if (!string.Equals(sort, SortDescending, StringComparison.OrdinalIgnoreCase))
            {
                errors.Add(Error.Validation(LotErrorCodes.SortInvalid, "Sort must be createdAtUtc or -createdAtUtc."));
            }
        }

        string? status = null;
        string? requestedStatus = query.Status?.Trim();
        if (!string.IsNullOrWhiteSpace(requestedStatus))
        {
            if (string.Equals(requestedStatus, LotListStatus.Available, StringComparison.OrdinalIgnoreCase))
            {
                status = LotListStatus.Available;
            } else if (string.Equals(requestedStatus, LotListStatus.Scheduled, StringComparison.OrdinalIgnoreCase))
            {
                status = LotListStatus.Scheduled;
            } else
            {
                errors.Add(Error.Validation(LotErrorCodes.StatusInvalid, "Status must be Available or Scheduled."));
            }
        }

        if (errors.Count > 0)
        {
            return Result<LotListResponse>.Failure(errors);
        }

        var page = await _repository.ListAsync(query.Page, query.PageSize, descending, status, cancellationToken).ConfigureAwait(false);
        var items = page.Items.Select(ToItem).ToList();
        return Result<LotListResponse>.Success(new LotListResponse(query.Page, query.PageSize, page.TotalCount, items));
    }

    private static LotListItemResponse ToItem(LotListRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        var species = Species.TryCreate(row.SpeciesCode);
        string englishName = species.IsSuccess ? species.Value.EnglishName : string.Empty;
        string scientificName = species.IsSuccess ? species.Value.ScientificName : string.Empty;
        return new LotListItemResponse(
            row.LotId,
            row.LandingId,
            row.SpeciesCode,
            englishName,
            scientificName,
            row.Grade,
            row.WeightKg,
            row.ReservePricePerKgRupiah,
            row.Version,
            row.CreatedAtUtc,
            row.Status,
            row.VesselName,
            row.CatchZoneCode,
            row.LandedAtUtc);
    }
}
