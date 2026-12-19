namespace TideBid.BuildingBlocks.StronglyTypedIds;

public interface IStronglyTypedId<TSelf>
    where TSelf : struct, IStronglyTypedId<TSelf>
{
    Guid Value { get; }

    static abstract TSelf FromGuid(Guid value);
}
