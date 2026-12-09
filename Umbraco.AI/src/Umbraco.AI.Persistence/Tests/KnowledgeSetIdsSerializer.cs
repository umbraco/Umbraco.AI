using System.Text.Json;

namespace Umbraco.AI.Persistence.Tests;

/// <summary>
/// Stores knowledge set IDs as a JSON array of strings (IDs are free-form, so no delimiter is safe).
/// </summary>
internal static class KnowledgeSetIdsSerializer
{
    /// <summary>
    /// Serializes the IDs, or returns <c>null</c> for an empty list.
    /// </summary>
    public static string? Serialize(IReadOnlyList<string> ids)
        => ids.Count > 0 ? JsonSerializer.Serialize(ids) : null;

    /// <summary>
    /// Deserializes the IDs; <c>null</c> or empty reads as an empty list.
    /// </summary>
    public static IReadOnlyList<string> Deserialize(string? json)
    {
        if (string.IsNullOrEmpty(json))
        {
            return Array.Empty<string>();
        }

        try
        {
            return JsonSerializer.Deserialize<List<string>>(json) ?? (IReadOnlyList<string>)Array.Empty<string>();
        }
        catch (JsonException)
        {
            // A malformed value must not stop the test (or run) from loading.
            return Array.Empty<string>();
        }
    }
}
