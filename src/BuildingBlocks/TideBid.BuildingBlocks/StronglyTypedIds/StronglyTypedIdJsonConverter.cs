using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace TideBid.BuildingBlocks.StronglyTypedIds;

public sealed class StronglyTypedIdJsonConverter<TSelf> : JsonConverter<TSelf>
    where TSelf : struct, IStronglyTypedId<TSelf>
{
    public override TSelf Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(typeToConvert);
        string? rawValue = reader.TokenType == JsonTokenType.String ? reader.GetString() : null;
        if (StronglyTypedId.TryParse<TSelf>(rawValue, out var id))
        {
            return id;
        }

        throw new JsonException($"'{rawValue}' is not a valid {typeToConvert.Name}.");
    }

    [SuppressMessage("Design", "CA1062:Validate arguments of public methods", Justification = "Utf8JsonWriter is guaranteed non-null by the serializer pipeline.")]
    public override void Write(Utf8JsonWriter writer, TSelf value, JsonSerializerOptions options)
    {
        writer.WriteStringValue(value.Value);
    }
}
