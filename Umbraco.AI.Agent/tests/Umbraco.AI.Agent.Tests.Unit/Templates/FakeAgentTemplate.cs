using System.Text.Json;

using Umbraco.AI.Agent.Core.Agents;
using Umbraco.AI.Agent.Core.Templates;

namespace Umbraco.AI.Agent.Tests.Unit.Templates;

/// <summary>
/// An agent template whose values a test sets directly.
/// </summary>
internal sealed class FakeAgentTemplate : IAIAgentTemplate
{
    public const string DefaultId = "fake-template";

    public string Id { get; init; } = DefaultId;

    public string Name { get; init; } = "Fake template";

    public string? Description { get; init; }

    public string? Icon { get; init; }

    public string Instructions { get; init; } = string.Empty;

    public IReadOnlyList<string> ToolIds { get; init; } = [];

    public IReadOnlyList<string> ToolScopeIds { get; init; } = [];

    public IReadOnlyList<string> KnowledgeSetIds { get; init; } = [];

    public IReadOnlyList<AIStarterPrompt> StarterPrompts { get; init; } = [];

    public JsonElement? OutputSchema { get; init; }

    public IReadOnlyList<string> DefaultSurfaceIds { get; init; } = [];

    /// <summary>
    /// Gets a template collection holding just this template.
    /// </summary>
    public AIAgentTemplateCollection AsCollection() => new(() => [this]);
}
