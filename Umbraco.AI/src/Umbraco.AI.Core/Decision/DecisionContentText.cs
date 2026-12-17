using System.Text;
using Microsoft.Extensions.AI;

#pragma warning disable MEAI001 // M.E.AI's decision types are experimental

namespace Umbraco.AI.Core.Decision;

/// <summary>
/// Reads the text out of the <see cref="AIContent"/> lists M.E.AI's decision questions, candidates and
/// levels carry their wording in.
/// </summary>
internal static class DecisionContentText
{
    /// <summary>
    /// The text of every <see cref="TextContent"/> in <paramref name="contents"/>, in order, joined by a
    /// new line. Other kinds of content are skipped. Empty when there is none.
    /// </summary>
    public static string Of(IList<AIContent>? contents)
    {
        if (contents is null)
        {
            return string.Empty;
        }

        var builder = new StringBuilder();
        foreach (var content in contents)
        {
            if (content is TextContent { Text: { Length: > 0 } text })
            {
                if (builder.Length > 0)
                {
                    builder.Append('\n');
                }

                builder.Append(text);
            }
        }

        return builder.ToString();
    }
}
