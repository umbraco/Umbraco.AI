using Umbraco.AI.Core.Tools;

namespace Umbraco.AI.Agent.Core.AGUI;

/// <summary>
/// What a person is shown when asked to approve a tool call. The one place it is worked out, for the run that
/// asks and for a chat read again later.
/// </summary>
/// <param name="Title">The tool's name.</param>
/// <param name="Message">What the call will do.</param>
/// <param name="ConfirmPhrase">The phrase to type before approving, or null when none is needed.</param>
internal sealed record AIToolApprovalPrompt(string Title, string Message, string? ConfirmPhrase)
{
    /// <summary>
    /// The prompt for a call, using the best that can be had: a lookup that fails leaves the raw arguments and
    /// no phrase.
    /// </summary>
    public static async Task<AIToolApprovalPrompt> BuildAsync(
        IAITool? tool,
        string toolName,
        IDictionary<string, object?>? arguments)
    {
        var message = tool is not null
            ? await tool.DescribeInvocationAsync(arguments) ?? FormatGenericArgsMessage(arguments)
            : FormatGenericArgsMessage(arguments);
        var confirmPhrase = tool is not null
            ? await tool.ResolveConfirmationPhraseAsync(arguments)
            : null;

        return new AIToolApprovalPrompt(tool?.Name ?? toolName, message, confirmPhrase);
    }

    /// <summary>
    /// The same prompt, or none when any of it could not be worked out, so that a missing
    /// <see cref="ConfirmPhrase"/> always means no phrase is needed. A tool that throws is left to the caller.
    /// </summary>
    /// <returns>The prompt, or null with the type of the failure a tool kept to itself.</returns>
    public static async Task<(AIToolApprovalPrompt? Prompt, Type? Failure)> TryBuildAsync(
        IAITool tool,
        IDictionary<string, object?>? arguments)
    {
        using var watch = AIToolLookupWatch.Start();
        var prompt = await BuildAsync(tool, tool.Id, arguments);

        return watch.Failure is null ? (prompt, null) : (null, watch.Failure);
    }

    // For a tool that doesn't describe its calls: the argument names and values still say more than the name alone.
    private static string FormatGenericArgsMessage(IDictionary<string, object?>? arguments)
    {
        if (arguments is null || arguments.Count == 0)
        {
            return "This action takes no arguments.";
        }

        var parts = arguments.Select(kvp => $"{kvp.Key}: {System.Text.Json.JsonSerializer.Serialize(kvp.Value)}");
        return string.Join(", ", parts);
    }
}
