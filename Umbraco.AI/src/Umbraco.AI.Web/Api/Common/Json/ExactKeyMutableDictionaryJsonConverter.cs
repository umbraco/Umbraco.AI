using System.Text.Json;
using System.Text.Json.Serialization;

namespace Umbraco.AI.Web.Api.Common.Json;

/// <summary>
/// Like <see cref="ExactKeyDictionaryJsonConverter{TValue}"/>, for properties typed as
/// <see cref="IDictionary{TKey, TValue}"/>. Writes keys exactly as stored, ignoring
/// <see cref="JsonSerializerOptions.DictionaryKeyPolicy"/>.
/// </summary>
/// <typeparam name="TValue">The dictionary value type.</typeparam>
internal sealed class ExactKeyMutableDictionaryJsonConverter<TValue> : JsonConverter<IDictionary<string, TValue>>
{
    /// <inheritdoc />
    public override IDictionary<string, TValue>? Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options)
        // The key policy only applies when writing, so the default read already keeps keys as sent.
        => JsonSerializer.Deserialize<Dictionary<string, TValue>>(ref reader, options);

    /// <inheritdoc />
    public override void Write(
        Utf8JsonWriter writer,
        IDictionary<string, TValue> value,
        JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        foreach (var (key, item) in value)
        {
            writer.WritePropertyName(key);
            JsonSerializer.Serialize(writer, item, options);
        }

        writer.WriteEndObject();
    }
}
