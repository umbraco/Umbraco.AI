using System.Text;
using System.Text.Json;

using Microsoft.Extensions.AI;

using Umbraco.AI.Core.Contexts;
using Umbraco.AI.Core.Contexts.Resolvers;
using Umbraco.AI.Core.EntityAdapter;
using Umbraco.AI.Core.RuntimeContext;

namespace Umbraco.AI.Agent.Core.Memory;

/// <summary>
/// Works out what this turn read that the user didn't type, for the save checks.
/// </summary>
internal static class AIMemoryOutsideContentBuilder
{
    /// <summary>
    /// What this turn's messages and run carry.
    /// </summary>
    /// <param name="OutsideContent">The content the user didn't type.</param>
    /// <param name="UserText">What the user typed in the latest message.</param>
    internal sealed record Turn(AIMemoryOutsideContent OutsideContent, string? UserText);

    /// <summary>
    /// Builds the turn from the messages after the user's latest message, plus what the run's context sent with it.
    /// </summary>
    /// <param name="messages">The run's messages, history included.</param>
    /// <param name="runtimeContext">The run's runtime context, if there is one.</param>
    /// <param name="entityContextHelper">Formats the open entity and element as the model saw them.</param>
    /// <param name="memoryBlockResourceId">The memory block's own resource, which is not outside content.</param>
    public static Turn Build(
        IList<ChatMessage>? messages,
        AIRuntimeContext? runtimeContext,
        IAIEntityContextHelper entityContextHelper,
        Guid? memoryBlockResourceId)
    {
        var texts = new List<string>();
        string? userText = null;

        if (messages is { Count: > 0 })
        {
            var lastUser = LastIndexOfRole(messages, ChatRole.User);
            if (lastUser >= 0)
            {
                userText = string.Join("\n", messages[lastUser].Contents.OfType<TextContent>().Select(t => t.Text));
                texts.AddRange(messages[lastUser].Contents.Select(AttachmentText).OfType<string>());
            }

            texts.AddRange(ToolResultTexts(messages.Skip(lastUser + 1).ToList()));
        }

        if (runtimeContext is not null)
        {
            if (runtimeContext.GetValue<AISerializedEntity>(Umbraco.AI.Core.Constants.ContextKeys.SerializedEntity) is { } entity)
            {
                texts.Add(entityContextHelper.FormatForLlm(entity));
            }

            if (runtimeContext.GetValue<AISerializedEntity>(Umbraco.AI.Core.Constants.ContextKeys.SerializedElement) is { } element)
            {
                texts.Add(entityContextHelper.FormatElementForLlm(element));
            }

            var resources = runtimeContext.GetValue<IReadOnlyList<AIContextResolverResource>>(Umbraco.AI.Core.Constants.ContextKeys.AdditionalResources);
            if (resources is not null)
            {
                var ownContentIds = runtimeContext.GetValue<IReadOnlyCollection<Guid>>(Constants.ContextKeys.OwnContentResourceIds) ?? [];
                // Only "always" resources are in the prompt; an on-demand one reaches the model as a tool result.
                // A resource the host authored itself for the run is the space's own content, not outside content.
                texts.AddRange(resources
                    .Where(r => r.InjectionMode == AIContextResourceInjectionMode.Always
                                && r.Id != memoryBlockResourceId
                                && !ownContentIds.Contains(r.Id))
                    .Select(ResourceText));
            }
        }

        return new Turn(new AIMemoryOutsideContent(texts), userText);
    }

    private static int LastIndexOfRole(IList<ChatMessage> messages, ChatRole role)
    {
        for (var i = messages.Count - 1; i >= 0; i--)
        {
            if (messages[i].Role == role)
            {
                return i;
            }
        }

        return -1;
    }

    // The memory tools' own results restate what was just saved, so they never count as content read.
    private static IEnumerable<string> ToolResultTexts(IReadOnlyList<ChatMessage> turnMessages)
    {
        var ownCallIds = turnMessages
            .SelectMany(m => m.Contents.OfType<FunctionCallContent>())
            .Where(c => c.Name is AIMemoryTools.RememberName or AIMemoryTools.ForgetName)
            .Select(c => c.CallId)
            .ToHashSet(StringComparer.Ordinal);

        return turnMessages
            .SelectMany(m => m.Contents.OfType<FunctionResultContent>())
            .Where(r => !ownCallIds.Contains(r.CallId))
            .Select(r => ResultText(r.Result));
    }

    private static string ResultText(object? result) => result switch
    {
        null => string.Empty,
        string text => text,
        JsonElement json => json.ValueKind == JsonValueKind.String ? json.GetString() ?? string.Empty : json.GetRawText(),
        _ => JsonSerializer.Serialize(result)
    };

    private static string? AttachmentText(AIContent content) => content switch
    {
        DataContent data when IsText(data.MediaType) => Encoding.UTF8.GetString(data.Data.Span),
        DataContent data => $"[attachment: {data.Name ?? data.MediaType}]",
        UriContent uri => $"[attachment: {uri.Uri}]",
        HostedFileContent file => $"[attachment: {file.FileId}]",
        _ => null
    };

    private static bool IsText(string mediaType)
        => mediaType.StartsWith("text/", StringComparison.OrdinalIgnoreCase)
           || mediaType.EndsWith("json", StringComparison.OrdinalIgnoreCase)
           || mediaType.EndsWith("xml", StringComparison.OrdinalIgnoreCase);

    private static string ResourceText(AIContextResolverResource resource)
    {
        var settings = resource.Settings switch
        {
            null => string.Empty,
            string text => text,
            _ => SerializeSettings(resource.Settings)
        };

        return string.Join("\n", new[] { resource.Name, resource.Description, settings }.Where(s => !string.IsNullOrWhiteSpace(s)));
    }

    private static string SerializeSettings(object settings)
    {
        try
        {
            return JsonSerializer.Serialize(settings);
        }
        catch (NotSupportedException)
        {
            // A settings type JSON can't write still counts as a resource; its text form is the best we have.
            return settings.ToString() ?? string.Empty;
        }
    }
}
