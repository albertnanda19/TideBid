using TideBid.BuildingBlocks.Results;

namespace TideBid.Landing.Application.GetLotLabel;

public interface ILotLabelRenderer
{
    Task<Result<byte[]>> RenderAsync(LotLabel label, CancellationToken cancellationToken = default);
}
