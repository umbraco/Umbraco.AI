using System.ClientModel;
using System.ClientModel.Primitives;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Umbraco.AI.Cloudflare;

/// <summary>
/// Reshapes outgoing Chat Completions requests so Workers AI's strict message validation accepts them.
/// </summary>
/// <remarks>
/// Workers AI validates <c>messages</c> against a narrower schema than OpenAI does. Two shapes the OpenAI client
/// legitimately sends are rejected with a 400 ("Type mismatch of '/messages/N/content', 'array' not in 'string'" and
/// "required properties at '/messages/N' are 'role,content'"), which breaks any conversation that replays tool calls:
/// <list type="bullet">
/// <item><description>Text content sent as an array of text parts. It is flattened to a plain string.</description></item>
/// <item><description>An assistant message that only carries <c>tool_calls</c> and has no <c>content</c>. It gets an empty string.</description></item>
/// </list>
/// Content containing anything other than text parts (for example images) is left untouched.
/// </remarks>
internal sealed class CloudflareChatMessagePolicy : PipelinePolicy
{
    private const string ChatCompletionsPath = "/chat/completions";

    public override void Process(PipelineMessage message, IReadOnlyList<PipelinePolicy> pipeline, int currentIndex)
    {
        NormalizeRequest(message.Request);
        ProcessNext(message, pipeline, currentIndex);
    }

    public override async ValueTask ProcessAsync(PipelineMessage message, IReadOnlyList<PipelinePolicy> pipeline, int currentIndex)
    {
        NormalizeRequest(message.Request);
        await ProcessNextAsync(message, pipeline, currentIndex);
    }

    /// <summary>
    /// Rewrites the request body in place when it is a chat completion whose messages need reshaping.
    /// </summary>
    private static void NormalizeRequest(PipelineRequest request)
    {
        if (request.Content is null
            || request.Uri is null
            || !request.Uri.AbsolutePath.EndsWith(ChatCompletionsPath, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        using var buffer = new MemoryStream();
        request.Content.WriteTo(buffer);

        var normalized = NormalizeBody(System.Text.Encoding.UTF8.GetString(buffer.GetBuffer(), 0, (int)buffer.Length));
        if (normalized is not null)
        {
            request.Content = BinaryContent.Create(BinaryData.FromString(normalized));
        }
    }

    /// <summary>
    /// Returns the reshaped JSON body, or <c>null</c> when nothing needed changing (or the body is not a chat request).
    /// </summary>
    internal static string? NormalizeBody(string json)
    {
        JsonNode? root;
        try
        {
            root = JsonNode.Parse(json);
        }
        catch (JsonException)
        {
            return null;
        }

        if (root is not JsonObject body || body["messages"] is not JsonArray messages)
        {
            return null;
        }

        var changed = false;
        foreach (var item in messages)
        {
            if (item is not JsonObject message)
            {
                continue;
            }

            var content = message["content"];
            if (content is null)
            {
                message["content"] = string.Empty;
                changed = true;
            }
            else if (content is JsonArray parts && TryFlattenTextParts(parts, out var text))
            {
                message["content"] = text;
                changed = true;
            }
        }

        return changed ? body.ToJsonString() : null;
    }

    private static bool TryFlattenTextParts(JsonArray parts, out string text)
    {
        var texts = new List<string>(parts.Count);
        foreach (var part in parts)
        {
            if (part is JsonObject obj
                && obj["type"]?.GetValue<string>() == "text"
                && obj["text"] is JsonValue value
                && value.TryGetValue<string>(out var partText))
            {
                texts.Add(partText);
                continue;
            }

            text = string.Empty;
            return false;
        }

        text = string.Join("\n", texts);
        return true;
    }
}
