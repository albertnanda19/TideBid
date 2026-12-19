namespace TideBid.BuildingBlocks.StronglyTypedIds;

public static class StronglyTypedId
{
    public static TSelf Create<TSelf>(TimeProvider timeProvider)
        where TSelf : struct, IStronglyTypedId<TSelf>
    {
        ArgumentNullException.ThrowIfNull(timeProvider);
        return TSelf.FromGuid(Guid.CreateVersion7(timeProvider.GetUtcNow()));
    }

    public static TSelf Empty<TSelf>()
        where TSelf : struct, IStronglyTypedId<TSelf> => TSelf.FromGuid(Guid.Empty);

    public static TSelf Parse<TSelf>(string value)
        where TSelf : struct, IStronglyTypedId<TSelf>
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, nameof(value));
        return Guid.TryParse(value, out var guid)
            ? TSelf.FromGuid(guid)
            : throw new FormatException($"'{value}' is not a valid identifier.");
    }

    public static bool TryParse<TSelf>(string? value, out TSelf id)
        where TSelf : struct, IStronglyTypedId<TSelf>
    {
        if (Guid.TryParse(value, out var guid))
        {
            id = TSelf.FromGuid(guid);
            return true;
        }

        id = default;
        return false;
    }
}
