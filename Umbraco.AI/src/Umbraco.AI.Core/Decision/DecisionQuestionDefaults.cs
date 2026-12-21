using System.Globalization;

namespace Umbraco.AI.Core.Decision;

/// <summary>
/// The defaults the Management API and Umbraco.AI.Automate both apply when they build M.E.AI decision
/// questions from loosely-specified input, kept here so the two agree.
/// </summary>
/// <remarks>Used by Umbraco.AI.Web and Umbraco.AI.Automate via InternalsVisibleTo.</remarks>
internal static class DecisionQuestionDefaults
{
    /// <summary>
    /// The id of the score level at <paramref name="index"/> when levels carry no ids of their own: its
    /// position ("0", "1", ...), so two levels with the same wording stay apart.
    /// </summary>
    public static string PositionalLevelId(int index) => index.ToString(CultureInfo.InvariantCulture);

    /// <summary>
    /// A candidate or level's description, or <paramref name="id"/> when it has none: M.E.AI needs a
    /// non-empty one, and the id is the best description available.
    /// </summary>
    public static string DescriptionOrId(string? description, string id)
        => string.IsNullOrWhiteSpace(description) ? id : description;
}
