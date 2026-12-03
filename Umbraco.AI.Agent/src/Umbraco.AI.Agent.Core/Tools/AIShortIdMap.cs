using System.Globalization;
using Umbraco.Cms.Core;

namespace Umbraco.AI.Agent.Core.Tools;

/// <summary>
/// The outcome of mapping a short id back to an entity.
/// </summary>
internal enum AIShortIdStatus
{
    /// <summary>
    /// Exactly one entity matches.
    /// </summary>
    Success,

    /// <summary>
    /// Nothing in the map matches.
    /// </summary>
    NotFound,

    /// <summary>
    /// More than one entity matches, so the id is refused rather than guessed.
    /// </summary>
    Ambiguous
}

/// <summary>
/// Shows a model short ids for a list of entities, and maps the ids it hands back to the entities of that list.
/// A short id is the first 8 characters of the entity's Guid (32 hex characters, no dashes), made longer only
/// where two entities of the list would otherwise share it. Only the entities passed in can be found, so an
/// id for anything else is never resolved.
/// </summary>
internal sealed class AIShortIdMap
{
    /// <summary>
    /// The shortest id shown.
    /// </summary>
    internal const int MinLength = 8;

    private readonly Dictionary<Guid, string> _shortIds;
    private readonly List<(string Key, Guid Id)> _keys;

    /// <summary>
    /// Initializes a new instance of the <see cref="AIShortIdMap"/> class.
    /// </summary>
    /// <param name="ids">The entity ids this run can see.</param>
    public AIShortIdMap(IEnumerable<Guid> ids)
    {
        _keys = ids.Distinct().Select(id => (Key: ToKey(id), Id: id)).ToList();
        _shortIds = _keys.ToDictionary(k => k.Id, k => k.Key[..LengthFor(k.Key)]);
    }

    /// <summary>
    /// Gets the short id to show for an entity of the list.
    /// </summary>
    /// <param name="id">The entity id.</param>
    /// <exception cref="KeyNotFoundException">The id isn't in the list.</exception>
    public string GetShortId(Guid id) => _shortIds[id];

    /// <summary>
    /// Maps a short id back to the entity it names.
    /// </summary>
    /// <param name="shortId">The short id, as shown or longer.</param>
    public Attempt<Guid, AIShortIdStatus> ResolveShortId(string? shortId)
    {
        var prefix = (shortId ?? string.Empty).Replace("-", string.Empty).Trim().ToLowerInvariant();
        if (prefix.Length < MinLength)
        {
            return Attempt<Guid, AIShortIdStatus>.Fail(AIShortIdStatus.NotFound);
        }

        var matches = _keys.Where(k => k.Key.StartsWith(prefix, StringComparison.Ordinal)).Take(2).ToList();
        return matches.Count switch
        {
            0 => Attempt<Guid, AIShortIdStatus>.Fail(AIShortIdStatus.NotFound),
            1 => Attempt<Guid, AIShortIdStatus>.Succeed(AIShortIdStatus.Success, matches[0].Id),
            _ => Attempt<Guid, AIShortIdStatus>.Fail(AIShortIdStatus.Ambiguous)
        };
    }

    private int LengthFor(string key)
    {
        var longestShared = 0;
        foreach (var other in _keys)
        {
            if (!ReferenceEquals(other.Key, key) && other.Key != key)
            {
                longestShared = Math.Max(longestShared, SharedPrefixLength(key, other.Key));
            }
        }

        return Math.Min(key.Length, Math.Max(MinLength, longestShared + 1));
    }

    private static int SharedPrefixLength(string a, string b)
    {
        var length = 0;
        while (length < a.Length && length < b.Length && a[length] == b[length])
        {
            length++;
        }

        return length;
    }

    private static string ToKey(Guid id) => id.ToString("N", CultureInfo.InvariantCulture);
}
