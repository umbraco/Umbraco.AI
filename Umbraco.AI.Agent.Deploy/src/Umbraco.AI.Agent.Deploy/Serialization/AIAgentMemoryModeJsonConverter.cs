using System.Text.Json;
using System.Text.Json.Serialization;

using Umbraco.AI.Agent.Core.Agents;

namespace Umbraco.AI.Agent.Deploy.Serialization;

/// <summary>
/// Writes an agent's memory mode by name (the same camelCase name the agent config is stored with) and reads
/// a name or a number. A value this version doesn't know reads as <see cref="AIAgentMemoryMode.Off"/>:
/// an artifact from a newer version must not fail the whole import, and Off is the mode that remembers nothing.
/// </summary>
internal sealed class AIAgentMemoryModeJsonConverter : JsonConverter<AIAgentMemoryMode>
{
    public override AIAgentMemoryMode Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        switch (reader.TokenType)
        {
            case JsonTokenType.String:
                return Enum.TryParse<AIAgentMemoryMode>(reader.GetString(), ignoreCase: true, out var named)
                    && Enum.IsDefined(named)
                        ? named
                        : AIAgentMemoryMode.Off;

            case JsonTokenType.Number:
                return reader.TryGetInt32(out var number) && Enum.IsDefined(typeof(AIAgentMemoryMode), number)
                    ? (AIAgentMemoryMode)number
                    : AIAgentMemoryMode.Off;

            default:
                // Objects and arrays are skipped by the caller's reader position, so consume them here.
                reader.Skip();
                return AIAgentMemoryMode.Off;
        }
    }

    public override void Write(Utf8JsonWriter writer, AIAgentMemoryMode value, JsonSerializerOptions options)
        => writer.WriteStringValue(JsonNamingPolicy.CamelCase.ConvertName(value.ToString()));
}
