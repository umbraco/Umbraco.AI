using Umbraco.AI.Core.Tools.Context;

namespace Umbraco.AI.Core.Contexts;

/// <summary>
/// Finds the Markdown heading lines in a resource's text, so an agent can jump to a section by offset.
/// </summary>
internal static class AIContextSectionScanner
{
    /// <summary>
    /// Scans the text for Markdown headings (<c>#</c> to <c>######</c>), skipping fenced code blocks.
    /// </summary>
    /// <param name="text">The final text the resource is read from.</param>
    /// <param name="maxEntries">The most entries to return. Over it, the deepest levels are dropped first.</param>
    /// <returns>The headings in text order, each with the offset of its line start.</returns>
    internal static IReadOnlyList<ContextResourceSection> Scan(string text, int maxEntries)
    {
        var all = new List<ContextResourceSection>();
        char? fence = null;
        var fenceLength = 0;
        var position = 0;

        while (position < text.Length)
        {
            var lineEnd = text.IndexOf('\n', position);
            var next = lineEnd < 0 ? text.Length : lineEnd + 1;
            var line = text.AsSpan(position, (lineEnd < 0 ? text.Length : lineEnd) - position).TrimEnd('\r');

            var indent = 0;
            while (indent < line.Length && indent < 4 && line[indent] == ' ')
            {
                indent++;
            }

            if (indent < 4)
            {
                var body = line[indent..];
                if (TryReadFence(body, out var marker, out var length))
                {
                    if (fence is null)
                    {
                        fence = marker;
                        fenceLength = length;
                    }
                    else if (fence == marker && length >= fenceLength && body[length..].Trim().IsEmpty)
                    {
                        fence = null;
                    }
                }
                else if (fence is null && TryReadHeading(body, out var level, out var title))
                {
                    all.Add(new ContextResourceSection(title, level, position));
                }
            }

            position = next;
        }

        if (maxEntries <= 0 || all.Count <= maxEntries)
        {
            return all;
        }

        // Keep the deepest level that still fits, so the top levels stay whole.
        var topLevel = all.Min(s => s.Level);
        var keepLevel = 0;
        for (var level = topLevel; level <= 6; level++)
        {
            if (all.Count(s => s.Level <= level) > maxEntries)
            {
                break;
            }

            keepLevel = level;
        }

        // Even the top level alone overflows: keep the first entries of it.
        return keepLevel > 0
            ? all.Where(s => s.Level <= keepLevel).ToList()
            : all.Where(s => s.Level == topLevel).Take(maxEntries).ToList();
    }

    private static bool TryReadFence(ReadOnlySpan<char> body, out char marker, out int length)
    {
        marker = default;
        length = 0;
        if (body.Length < 3 || (body[0] != '`' && body[0] != '~'))
        {
            return false;
        }

        marker = body[0];
        while (length < body.Length && body[length] == marker)
        {
            length++;
        }

        return length >= 3;
    }

    private static bool TryReadHeading(ReadOnlySpan<char> body, out int level, out string title)
    {
        level = 0;
        title = string.Empty;
        while (level < body.Length && body[level] == '#')
        {
            level++;
        }

        if (level is < 1 or > 6 || (level < body.Length && body[level] != ' ' && body[level] != '\t'))
        {
            return false;
        }

        var rest = body[level..].Trim();
        // An optional closing run of # is not part of the title.
        var trimmed = rest.TrimEnd('#');
        if (trimmed.Length < rest.Length && (trimmed.IsEmpty || trimmed[^1] == ' ' || trimmed[^1] == '\t'))
        {
            rest = trimmed.TrimEnd();
        }

        title = rest.ToString();
        return title.Length > 0;
    }
}
