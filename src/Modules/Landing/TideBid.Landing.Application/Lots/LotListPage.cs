namespace TideBid.Landing.Application.Lots;

public sealed record LotListPage(IReadOnlyList<LotListRow> Items, int TotalCount);
