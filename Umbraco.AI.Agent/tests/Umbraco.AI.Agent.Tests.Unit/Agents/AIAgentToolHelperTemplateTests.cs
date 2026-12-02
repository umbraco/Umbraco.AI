using Shouldly;

using Umbraco.AI.Agent.Core.Agents;
using Umbraco.AI.Agent.Core.Templates;
using Umbraco.AI.Agent.Tests.Unit.Templates;
using Umbraco.AI.Core.Tools;

using Xunit;

namespace Umbraco.AI.Agent.Tests.Unit.Agents;

/// <summary>
/// A linked agent's backend tools include its template's tools and scopes, and user group denies still
/// apply to them.
/// </summary>
public class AIAgentToolHelperTemplateTests
{
    private static readonly Guid RestrictedGroup = Guid.NewGuid();

    private static readonly AIToolCollection Tools = new(() =>
    [
        new TestTool("get-page", "content-read"),
        new TestTool("search-pages", "search"),
        new TestTool("delete-page", "content-write"),
    ]);

    private static readonly AIAgentTemplateCollection Templates = new FakeAgentTemplate
    {
        ToolIds = ["delete-page"],
        ToolScopeIds = ["content-read"],
    }.AsCollection();

    [Fact]
    public void GetAllowedToolIds_LinkedAgent_IncludesTheTemplatesToolsAndScopes()
    {
        var agent = LinkedAgent(new AIStandardAgentConfig { AllowedToolScopeIds = ["search"] });

        var allowed = AIAgentToolHelper.GetAllowedToolIds(agent, Tools, templates: Templates);

        allowed.ShouldBe(["get-page", "search-pages", "delete-page"], ignoreOrder: true);
    }

    [Fact]
    public void GetAllowedToolIds_TemplateToolDeniedForTheUsersGroup_IsNotAllowed()
    {
        var agent = LinkedAgent(new AIStandardAgentConfig
        {
            UserGroupPermissions = new Dictionary<Guid, AIAgentUserGroupPermissions>
            {
                [RestrictedGroup] = new() { DeniedToolIds = ["delete-page"], DeniedToolScopeIds = ["content-read"] },
            },
        });

        var allowed = AIAgentToolHelper.GetAllowedToolIds(agent, Tools, [RestrictedGroup], Templates);

        allowed.ShouldBeEmpty();
    }

    [Fact]
    public void IsToolAllowed_LinkedAgent_AllowsATemplateTool()
    {
        var agent = LinkedAgent(new AIStandardAgentConfig());

        AIAgentToolHelper.IsToolAllowed(agent, "get-page", Tools, templates: Templates).ShouldBeTrue();
        AIAgentToolHelper.IsToolAllowed(agent, "get-page", Tools).ShouldBeFalse();
    }

    private static AIAgent LinkedAgent(AIStandardAgentConfig config)
        => new()
        {
            Alias = "seo",
            Name = "SEO",
            AgentType = AIAgentType.Standard,
            TemplateId = FakeAgentTemplate.DefaultId,
            Config = config,
        };

    private sealed class TestTool(string id, string scopeId) : IAITool
    {
        public string Id => id;
        public string Name => id;
        public string Description => string.Empty;
        public string ScopeId => scopeId;
        public bool IsDestructive => false;
        public IReadOnlyList<string> Tags => [];
        public Type? ArgsType => null;
        public Task<object> ExecuteAsync(object? args, CancellationToken cancellationToken = default)
            => Task.FromResult<object>("result");
    }
}
