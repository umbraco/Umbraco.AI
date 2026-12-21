namespace Umbraco.AI.Core.Contexts;

/// <summary>
/// Decides where injected text is cut so a line isn't split.
/// </summary>
internal static class AIInjectedTextCut
{
    /// <summary>
    /// Gets the length to keep from <paramref name="text"/>, or <c>null</c> when it is not cut
    /// (a <paramref name="limit"/> of 0 or less means no cap, as does text within the limit).
    /// Cuts at the last line break within the limit; with none, at the limit.
    /// </summary>
    public static int? GetCutLength(string text, int limit)
    {
        if (limit <= 0 || text.Length <= limit)
        {
            return null;
        }

        var lineBreak = text.LastIndexOf('\n', limit - 1);
        return lineBreak > 0 ? lineBreak : limit;
    }
}
