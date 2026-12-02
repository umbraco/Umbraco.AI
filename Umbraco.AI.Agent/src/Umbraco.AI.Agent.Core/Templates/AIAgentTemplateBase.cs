using System.Reflection;
using System.Text.Json;

using Umbraco.AI.Agent.Core.Agents;

namespace Umbraco.AI.Agent.Core.Templates;

/// <summary>
/// Base class for agent templates. Reads the ID, name, description and icon from the
/// <see cref="AIAgentTemplateAttribute"/>, and defaults every list to empty.
/// </summary>
/// <example>
/// <code>
/// [AIAgentTemplate("umbraco-seo-reviewer", "SEO Reviewer")]
/// public class SeoReviewerTemplate : AIAgentTemplateBase
/// {
///     private static readonly string _instructions = ReadEmbeddedResource&lt;SeoReviewerTemplate&gt;("SeoReviewer.md");
///
///     public override string Instructions =&gt; _instructions;
///     public override IReadOnlyList&lt;string&gt; ToolScopeIds =&gt; ["content-read"];
///     public override IReadOnlyList&lt;string&gt; KnowledgeSetIds =&gt; ["umbraco-seo"];
/// }
/// </code>
/// </example>
public abstract class AIAgentTemplateBase : IAIAgentTemplate
{
    /// <inheritdoc />
    public string Id { get; }

    /// <inheritdoc />
    public string Name { get; }

    /// <inheritdoc />
    public string? Description { get; }

    /// <inheritdoc />
    public string? Icon { get; }

    /// <inheritdoc />
    public abstract string Instructions { get; }

    /// <inheritdoc />
    public virtual IReadOnlyList<string> ToolIds => [];

    /// <inheritdoc />
    public virtual IReadOnlyList<string> ToolScopeIds => [];

    /// <inheritdoc />
    public virtual IReadOnlyList<string> KnowledgeSetIds => [];

    /// <inheritdoc />
    public virtual IReadOnlyList<AIStarterPrompt> StarterPrompts => [];

    /// <inheritdoc />
    public virtual JsonElement? OutputSchema => null;

    /// <inheritdoc />
    public virtual IReadOnlyList<string> DefaultSurfaceIds => [];

    /// <summary>
    /// Initializes a new instance of the <see cref="AIAgentTemplateBase"/> class.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// Thrown when the derived class is missing the <see cref="AIAgentTemplateAttribute"/>.
    /// </exception>
    protected AIAgentTemplateBase()
    {
        var attribute = GetType().GetCustomAttribute<AIAgentTemplateAttribute>(inherit: false)
            ?? throw new InvalidOperationException(
                $"The agent template '{GetType().FullName}' is missing the required {nameof(AIAgentTemplateAttribute)}.");

        Id = attribute.Id;
        Name = attribute.Name;
        Description = attribute.Description;
        Icon = attribute.Icon;
    }

    /// <summary>
    /// Reads a text resource embedded in the assembly that defines <typeparamref name="T"/>, such as a
    /// markdown file holding a template's instructions.
    /// </summary>
    /// <typeparam name="T">A type in the assembly that embeds the resource, usually the template itself.</typeparam>
    /// <param name="resourceName">
    /// The full manifest resource name, or its ending (e.g. <c>SeoReviewer.md</c>). An ending must match
    /// exactly one resource.
    /// </param>
    /// <returns>The resource's text.</returns>
    /// <exception cref="InvalidOperationException">Thrown when no resource, or more than one, matches.</exception>
    /// <remarks>
    /// Instructions are read on every run, so store the result in a static field rather than reading the
    /// resource in the <see cref="Instructions"/> getter.
    /// </remarks>
    protected static string ReadEmbeddedResource<T>(string resourceName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(resourceName);

        var assembly = typeof(T).Assembly;
        var names = assembly.GetManifestResourceNames();
        var matches = names.Contains(resourceName, StringComparer.Ordinal)
            ? [resourceName]
            : names.Where(n => n.EndsWith("." + resourceName, StringComparison.Ordinal)).ToArray();

        if (matches.Length != 1)
        {
            throw new InvalidOperationException(matches.Length == 0
                ? $"No embedded resource matching '{resourceName}' was found in '{assembly.GetName().Name}'."
                : $"More than one embedded resource in '{assembly.GetName().Name}' matches '{resourceName}': {string.Join(", ", matches)}.");
        }

        using var stream = assembly.GetManifestResourceStream(matches[0])!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
