using System.Text.Json;
using System.Text.Json.Serialization;

namespace Umbraco.AI.Agent.Conversations.Persistence.Conversations;

/// <summary>
/// Reads and writes the <c>Contexts</c> column shared by conversations and projects: the attached
/// <c>AIContext</c> ids, in order, each with who attached it. Writes <c>[{"id":…,"addedBy":…}]</c>
/// (<c>addedBy</c> omitted when unknown). Reads that and the older plain id array (<c>["…"]</c>) the
/// column held as <c>ContextIds</c>, so existing rows need no data migration.
/// </summary>
internal static class AttachedContextsJson
{
    private sealed class Entry
    {
        [JsonPropertyName("id")]
        public Guid Id { get; set; }

        [JsonPropertyName("addedBy")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public Guid? AddedBy { get; set; }
    }

    /// <summary>
    /// Serializes the ids in order, attaching each one's contributor when <paramref name="addedBy"/>
    /// has it. Returns null for an empty list, as the column always has.
    /// </summary>
    public static string? Serialize(IList<Guid> contextIds, IDictionary<Guid, Guid> addedBy)
    {
        if (contextIds.Count == 0)
        {
            return null;
        }

        var entries = contextIds.Select(id => new Entry
        {
            Id = id,
            AddedBy = addedBy.TryGetValue(id, out var userKey) ? userKey : null,
        });

        return JsonSerializer.Serialize(entries);
    }

    /// <summary>
    /// Reads either stored form. Unreadable JSON reads as no contexts, as the old reader did.
    /// </summary>
    public static (IList<Guid> ContextIds, IDictionary<Guid, Guid> AddedBy) Deserialize(string? json)
    {
        var ids = new List<Guid>();
        var addedBy = new Dictionary<Guid, Guid>();

        if (string.IsNullOrWhiteSpace(json))
        {
            return (ids, addedBy);
        }

        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Array)
            {
                return (ids, addedBy);
            }

            foreach (var element in document.RootElement.EnumerateArray())
            {
                if (element.ValueKind == JsonValueKind.String && element.TryGetGuid(out var plainId))
                {
                    ids.Add(plainId);
                    continue;
                }

                if (element.ValueKind != JsonValueKind.Object
                    || !element.TryGetProperty("id", out var idElement)
                    || !idElement.TryGetGuid(out var id))
                {
                    continue;
                }

                ids.Add(id);
                if (element.TryGetProperty("addedBy", out var addedByElement)
                    && addedByElement.ValueKind == JsonValueKind.String
                    && addedByElement.TryGetGuid(out var userKey))
                {
                    addedBy[id] = userKey;
                }
            }
        }
        catch (JsonException)
        {
            return (new List<Guid>(), new Dictionary<Guid, Guid>());
        }

        return (ids, addedBy);
    }
}
