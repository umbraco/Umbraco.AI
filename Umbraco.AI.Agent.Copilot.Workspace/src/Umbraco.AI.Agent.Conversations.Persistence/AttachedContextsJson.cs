using System.Text.Json;
using System.Text.Json.Serialization;

namespace Umbraco.AI.Agent.Conversations.Persistence;

/// <summary>
/// Reads and writes the <c>Contexts</c> column of conversations and projects: the attached
/// <c>AIContext</c> ids, in order, each with who attached it. Writes <c>[{"id":…,"addedBy":…}]</c>
/// (<c>addedBy</c> left out when unknown). Also reads the plain id array (<c>["…"]</c>) that older
/// rows hold, so they need no data migration.
/// </summary>
internal static class AttachedContextsJson
{
    private sealed record Entry(
        [property: JsonPropertyName("id")] Guid Id,
        [property: JsonPropertyName("addedBy"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Guid? AddedBy);

    /// <summary>
    /// Serializes the ids in order with their contributors. Returns null for an empty list.
    /// </summary>
    /// <param name="contextIds">The attached context ids.</param>
    /// <param name="addedBy">Contributors by context id.</param>
    /// <param name="storedJson">
    /// The column's current value on an update. An id that <paramref name="addedBy"/> doesn't cover
    /// keeps its stored contributor, so a save that carries no attribution never erases it.
    /// </param>
    public static string? Serialize(IList<Guid> contextIds, IDictionary<Guid, Guid> addedBy, string? storedJson = null)
    {
        if (contextIds.Count == 0)
        {
            return null;
        }

        IDictionary<Guid, Guid> stored = Deserialize(storedJson).AddedBy;

        return JsonSerializer.Serialize(contextIds.Select(id => new Entry(
            id,
            addedBy.TryGetValue(id, out Guid userKey) || stored.TryGetValue(id, out userKey) ? userKey : null)));
    }

    /// <summary>
    /// Records <paramref name="userKey"/> on every context in a stored column that has no contributor. An
    /// empty or unreadable column is returned as it is, not rewritten empty.
    /// </summary>
    public static string? RecordMissingContributor(string? storedJson, Guid userKey)
    {
        (IList<Guid> contextIds, IDictionary<Guid, Guid> addedBy) = Deserialize(storedJson);
        if (contextIds.Count == 0)
        {
            return storedJson;
        }

        foreach (Guid contextId in contextIds)
        {
            addedBy.TryAdd(contextId, userKey);
        }

        return Serialize(contextIds, addedBy);
    }

    /// <summary>
    /// Reads either stored form. Unreadable JSON reads as no contexts.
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

            foreach (JsonElement element in document.RootElement.EnumerateArray())
            {
                if (element.ValueKind != JsonValueKind.Object)
                {
                    ids.Add(element.Deserialize<Guid>());
                    continue;
                }

                Entry entry = element.Deserialize<Entry>()!;
                ids.Add(entry.Id);
                if (entry.AddedBy is { } userKey)
                {
                    addedBy[entry.Id] = userKey;
                }
            }
        }
        catch (JsonException)
        {
            return ([], new Dictionary<Guid, Guid>());
        }

        return (ids, addedBy);
    }
}
