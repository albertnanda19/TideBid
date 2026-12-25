using System.Security.Cryptography;
using System.Text;

namespace TideBid.Landing.Application.LotScheduling;

public sealed class LotSchedulingCancellation
{
    public Guid Id { get; set; }

    public Guid LotId { get; set; }

    public Guid AuctionSessionId { get; set; }

    public DateTimeOffset OccurredAtUtc { get; set; }

    public static Guid DocumentIdFor(Guid lotId, Guid auctionSessionId)
    {
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes($"{lotId:N}:{auctionSessionId:N}"));
        return new Guid(hash[..16]);
    }
}
