namespace TideBid.Landing.Contracts.Lots;

public sealed record LotListResponse(
    int Page,
    int PageSize,
    int TotalCount,
    IReadOnlyList<LotListItemResponse> Items);
