using TideBid.BuildingBlocks.StronglyTypedIds;

namespace TideBid.UnitTests.BuildingBlocks;

internal readonly record struct WidgetId(Guid Value) : IStronglyTypedId<WidgetId>
{
    public static WidgetId FromGuid(Guid value) => new(value);

    public static WidgetId Create(TimeProvider timeProvider) => StronglyTypedId.Create<WidgetId>(timeProvider);

    public static WidgetId Parse(string value) => StronglyTypedId.Parse<WidgetId>(value);

    public static bool TryParse(string? value, out WidgetId id) => StronglyTypedId.TryParse(value, out id);

    public static WidgetId Empty => StronglyTypedId.Empty<WidgetId>();

    public override string ToString() => Value.ToString();
}
