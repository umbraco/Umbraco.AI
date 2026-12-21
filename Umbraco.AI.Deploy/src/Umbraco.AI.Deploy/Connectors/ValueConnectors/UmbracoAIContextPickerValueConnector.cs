using System.Text.Json;
using System.Text.Json.Nodes;

using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Deploy;
using Umbraco.Cms.Core.Models;
using Umbraco.Deploy.Core.Connectors.ValueConnectors;

namespace Umbraco.AI.Deploy.Connectors.ValueConnectors;

/// <summary>
/// Value connector for AI Context Picker property editor.
/// Converts stored context GUIDs to UDIs for deployment.
/// </summary>
public class UmbracoAIContextPickerValueConnector : ValueConnectorBase
{
    /// <inheritdoc />
    public override IEnumerable<string> PropertyEditorAliases => ["Uai.ContextPicker"];

    /// <inheritdoc />
    public override Task<string?> ToArtifactAsync(
        object? value,
        IPropertyType propertyType,
        ICollection<ArtifactDependency> dependencies,
        IContextCache contextCache,
        CancellationToken cancellationToken = default)
    {
        // A single pick is stored as one GUID string, "Allow Multiple" as a JSON array of GUID strings
        var isArray = TryReadArray(value, out var items);
        var singleValue = value as string;

        if (!isArray && string.IsNullOrWhiteSpace(singleValue))
        {
            return Task.FromResult<string?>(null);
        }

        var contextIds = (isArray ? items : new List<string?> { singleValue })
            .Select(item => Guid.TryParse(item, out var id) ? id : (Guid?)null)
            .OfType<Guid>()
            .ToList();

        if (contextIds.Count == 0)
        {
            return Task.FromResult<string?>(null);
        }

        var udis = new List<string>(contextIds.Count);
        foreach (var contextId in contextIds)
        {
            // Declaring the context as a Match dependency makes Deploy check it exists on the target
            var udi = new GuidUdi(UmbracoAIConstants.UdiEntityType.Context, contextId);
            dependencies.Add(new UmbracoAIArtifactDependency(udi, ArtifactDependencyMode.Match));
            udis.Add(udi.ToString());
        }

        return Task.FromResult<string?>(isArray ? JsonSerializer.Serialize(udis) : udis[0]);
    }

    /// <inheritdoc />
    public override Task<object?> FromArtifactAsync(
        string? value,
        IPropertyType propertyType,
        object? currentValue,
        IContextCache contextCache,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return Task.FromResult<object?>(null);
        }

        if (TryReadArray(value, out var items))
        {
            var guids = items
                .Select(ParseContextId)
                .OfType<Guid>()
                .Select(id => id.ToString())
                .ToList();

            return Task.FromResult<object?>(guids.Count == 0 ? null : JsonSerializer.Serialize(guids));
        }

        // Try to parse as UDI first (artifact format)
        if (UdiParser.TryParse(value, out Udi? udi) && udi is GuidUdi guidUdi)
        {
            // Existence is already enforced by the Match dependency declared on export
            return Task.FromResult<object?>(guidUdi.Guid.ToString());
        }

        // Fallback: try to parse as GUID directly (legacy format)
        return Task.FromResult<object?>(Guid.TryParse(value, out _) ? value : null);
    }

    // A UDI (artifact format) or a bare GUID (legacy format)
    private static Guid? ParseContextId(string? value)
    {
        if (UdiParser.TryParse(value, out Udi? udi) && udi is GuidUdi guidUdi)
        {
            return guidUdi.Guid;
        }

        return Guid.TryParse(value, out var id) ? id : null;
    }

    // Reads an array given as a JSON node, a JsonElement, a string collection (what Umbraco's serializer
    // yields for values inside blocks) or a JSON string. Anything else is a single value.
    private static bool TryReadArray(object? value, out List<string?> items)
    {
        items = [];

        switch (value)
        {
            case JsonArray node:
                items = node.Select(ReadNode).ToList();
                return true;
            case JsonElement { ValueKind: JsonValueKind.Array } element:
                items = element.EnumerateArray()
                    .Select(item => item.ValueKind == JsonValueKind.String ? item.GetString() : null)
                    .ToList();
                return true;
            case string text:
                if (!text.TrimStart().StartsWith('[') || TryParseArray(text) is not { } parsed)
                {
                    return false;
                }

                items = parsed.Select(ReadNode).ToList();
                return true;
            case IEnumerable<string> strings:
                items = strings.Cast<string?>().ToList();
                return true;
            default:
                return false;
        }
    }

    private static string? ReadNode(JsonNode? item)
        => item is JsonValue v && v.TryGetValue(out string? text) ? text : null;

    private static JsonArray? TryParseArray(string text)
    {
        try
        {
            return JsonNode.Parse(text) as JsonArray;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
