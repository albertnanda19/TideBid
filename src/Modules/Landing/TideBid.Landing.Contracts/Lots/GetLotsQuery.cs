namespace TideBid.Landing.Contracts.Lots;

public sealed record GetLotsQuery(int Page, int PageSize, string? Sort, string? Status);
