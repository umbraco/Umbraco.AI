using System.Text;
using System.Text.Json;

using Microsoft.Extensions.Options;

using Umbraco.AI.Core.Contexts.ResourceTypes;

namespace Umbraco.AI.Core.Contexts;

/// <summary>
/// Default implementation of <see cref="IAIContextProcessor"/>.
/// </summary>
internal sealed class AIContextProcessor : IAIContextProcessor
{
    private readonly AIContextResourceTypeCollection _resourceTypes;
    private readonly AIContextOptions _options;

    /// <summary>
    /// Initializes a new instance of the <see cref="AIContextProcessor"/> class.
    /// </summary>
    /// <param name="resourceTypes">The collection of resource types.</param>
    /// <param name="options">The context options.</param>
    public AIContextProcessor(AIContextResourceTypeCollection resourceTypes, IOptions<AIContextOptions> options)
    {
        _resourceTypes = resourceTypes;
        _options = options.Value;
    }

    /// <inheritdoc />
    public async Task<string> ProcessContextForLlmAsync(AIResolvedContext context, CancellationToken cancellationToken = default)
    {
        var hasInjected = context.InjectedResources.Count > 0;
        var hasOnDemand = context.OnDemandResources.Count > 0;

        if (!hasInjected && !hasOnDemand)
            return string.Empty;

        var sb = new StringBuilder();

        // Format injected (Always) resources
        if (hasInjected)
        {
            sb.AppendLine("## Context");
            sb.AppendLine();

            foreach (var resource in context.InjectedResources)
            {
                var formatted = await ProcessResourceForLlmAsync(resource, cancellationToken);
                formatted = CutInjectedText(context, resource, formatted);
                if (!string.IsNullOrWhiteSpace(formatted))
                {
                    sb.AppendLine($"### {resource.Name}");
                    sb.AppendLine(formatted);
                    sb.AppendLine();
                }
            }
        }

        // List on-demand resources so the LLM knows they're available
        if (hasOnDemand)
        {
            sb.AppendLine("## Available On-Demand Context Resources");
            sb.AppendLine();
            sb.AppendLine("The following context resources are available. Use the `get_context_resource` tool with the resource ID to retrieve the full content when needed:");
            sb.AppendLine();

            // Group by the context each resource came from so the model can tell which context
            // (e.g. which installed package's knowledge set) a resource belongs to. Grouping is
            // stable — GroupBy preserves the first-seen order of both groups and their members.
            var groups = context.OnDemandResources.GroupBy(r => r.ContextName);
            foreach (var group in groups)
            {
                sb.AppendLine($"### {group.Key}");
                var contextDescription = group.First().ContextDescription;
                if (!string.IsNullOrWhiteSpace(contextDescription))
                {
                    sb.AppendLine(contextDescription);
                }
                sb.AppendLine();

                foreach (var resource in group)
                {
                    sb.AppendLine($"- **{resource.Name}** (ID: `{resource.Id}`)");
                    if (!string.IsNullOrWhiteSpace(resource.Description))
                    {
                        sb.AppendLine($"  {resource.Description}");
                    }
                }

                sb.AppendLine();
            }
        }

        return sb.ToString().TrimEnd();
    }

    private string CutInjectedText(AIResolvedContext context, AIResolvedResource resource, string text)
    {
        var limit = _options.InjectedResourceMaxCharacters;
        if (limit <= 0 || text.Length <= limit)
            return text;

        // Cut at the last line break within the limit so a line isn't split; with none, cut at the limit.
        var lineBreak = text.LastIndexOf('\n', limit - 1);
        var cutLength = lineBreak > 0 ? lineBreak : limit;

        context.MarkCut(resource.Id);

        return text[..cutLength]
            + Environment.NewLine
            + $"[Showing the first {cutLength} of {text.Length} characters. Call get_context_resource with ID `{resource.Id}` and offset {cutLength} to read on.]";
    }

    /// <inheritdoc />
    public async Task<string> ProcessResourceForLlmAsync(AIResolvedResource resource, CancellationToken cancellationToken = default)
    {
        var resourceType = _resourceTypes.GetById(resource.ResourceTypeId);
        if (resourceType is not null)
        {
            var resolvedData = await resourceType.ResolveDataAsync(resource.Settings, cancellationToken);
            return resourceType.FormatDataForLlm(resolvedData);
        }

        // Fallback: return the settings as JSON string if resource type not found
        if (resource.Settings is null)
            return string.Empty;

        return resource.Settings is JsonElement jsonElement
            ? jsonElement.ToString()
            : JsonSerializer.Serialize(resource.Settings, Constants.DefaultJsonSerializerOptions);
    }
}
