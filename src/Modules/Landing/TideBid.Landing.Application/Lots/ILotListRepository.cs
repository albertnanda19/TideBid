namespace TideBid.Landing.Application.Lots;

public interface ILotListRepository
{
    Task<LotListPage> ListAsync(int page, int pageSize, bool descending, string? status, CancellationToken cancellationToken = default);
}
