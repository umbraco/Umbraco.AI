using Umbraco.Cms.Core.Services;

namespace Umbraco.AI.Agent.Conversations.Core.Conversations;

/// <summary>
/// The display names behind user keys.
/// </summary>
internal static class AIUserNames
{
    internal const string Unknown = "Unknown user";

    /// <summary>
    /// Looks every key up in one call. A user who no longer exists, or has no name, is <see cref="Unknown"/>.
    /// </summary>
    internal static async Task<IReadOnlyDictionary<Guid, string>> ResolveAsync(
        IUserService userService,
        IEnumerable<Guid> userKeys)
    {
        var keys = userKeys.Distinct().ToList();
        if (keys.Count == 0)
        {
            return new Dictionary<Guid, string>();
        }

        var users = (await userService.GetAsync(keys)).ToDictionary(u => u.Key, u => u.Name);

        return keys.ToDictionary(
            key => key,
            key => users.TryGetValue(key, out var name) && !string.IsNullOrWhiteSpace(name) ? name : Unknown);
    }
}
