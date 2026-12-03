using System.Text.Json;

using Shouldly;

using Umbraco.AI.Agent.Core.Agents;
using Umbraco.AI.Agent.Core.Templates;
using Umbraco.AI.Agent.Extensions;

using Xunit;

namespace Umbraco.AI.Agent.Tests.Unit.Templates;

/// <summary>
/// How a linked agent's own values combine with its template's (<c>GetEffectiveStandardConfig</c> and
/// <c>GetEffectiveStarterPrompts</c>).
/// </summary>
public class AIAgentTemplateEffectiveValuesTests
{
    private static readonly JsonElement TemplateSchema = JsonDocument.Parse("""{"type":"object","title":"template"}""").RootElement;
    private static readonly JsonElement SiteSchema = JsonDocument.Parse("""{"type":"object","title":"site"}""").RootElement;

    [Theory]
    [InlineData("Template.", null, "Template.")]
    [InlineData("Template.", "  ", "Template.")]
    [InlineData("", "Site.", "Site.")]
    [InlineData("Template.\n", "Site.", "Template.\n\nSite.")]
    public void Instructions_AreTheTemplatesFollowedByTheSites(string templateInstructions, string? siteInstructions, string expected)
    {
        var templates = new FakeAgentTemplate { Instructions = templateInstructions }.AsCollection();
        var agent = LinkedAgent(new AIStandardAgentConfig { Instructions = siteInstructions });

        agent.GetEffectiveStandardConfig(templates)!.Instructions.ShouldBe(expected);
    }

    [Fact]
    public void Lists_AreTheTemplatesFollowedByTheSites_WithoutDuplicates()
    {
        var templates = new FakeAgentTemplate
        {
            ToolIds = ["template-tool"],
            ToolScopeIds = ["content-read"],
            KnowledgeSetIds = ["seo"],
        }.AsCollection();
        var agent = LinkedAgent(new AIStandardAgentConfig
        {
            AllowedToolIds = ["site-tool", "TEMPLATE-TOOL"],
            AllowedToolScopeIds = ["search"],
            KnowledgeSetIds = ["brand", "seo"],
        });

        var config = agent.GetEffectiveStandardConfig(templates)!;

        config.AllowedToolIds.ShouldBe(["template-tool", "site-tool"]);
        config.AllowedToolScopeIds.ShouldBe(["content-read", "search"]);
        config.KnowledgeSetIds.ShouldBe(["seo", "brand"]);
    }

    [Fact]
    public void OutputSchema_IsTheTemplatesWhenItHasOne()
    {
        var agent = LinkedAgent(new AIStandardAgentConfig { OutputSchema = SiteSchema });

        var withSchema = agent.GetEffectiveStandardConfig(new FakeAgentTemplate { OutputSchema = TemplateSchema }.AsCollection())!;
        var withoutSchema = agent.GetEffectiveStandardConfig(new FakeAgentTemplate().AsCollection())!;

        withSchema.OutputSchema!.Value.GetProperty("title").GetString().ShouldBe("template");
        withoutSchema.OutputSchema!.Value.GetProperty("title").GetString().ShouldBe("site");
    }

    [Fact]
    public void SiteOwnedValues_AreKept()
    {
        var contextId = Guid.NewGuid();
        var permissions = new Dictionary<Guid, AIAgentUserGroupPermissions> { [Guid.NewGuid()] = new() };
        var agent = LinkedAgent(new AIStandardAgentConfig { ContextIds = [contextId], UserGroupPermissions = permissions });

        var config = agent.GetEffectiveStandardConfig(new FakeAgentTemplate().AsCollection())!;

        config.ContextIds.ShouldBe([contextId]);
        config.UserGroupPermissions.ShouldBeSameAs(permissions);
    }

    [Fact]
    public void GetEffectiveStandardConfig_NeverChangesTheAgent()
    {
        var templates = new FakeAgentTemplate { Instructions = "Template.", ToolScopeIds = ["content-read"] }.AsCollection();
        var own = new AIStandardAgentConfig { Instructions = "Site.", AllowedToolScopeIds = ["search"] };
        var agent = LinkedAgent(own);

        var effective = agent.GetEffectiveStandardConfig(templates);

        effective.ShouldNotBeSameAs(own);
        own.Instructions.ShouldBe("Site.");
        own.AllowedToolScopeIds.ShouldBe(["search"]);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("not-installed")]
    public void AnAgentWithoutAnInstalledTemplate_GetsItsOwnValues(string? templateId)
    {
        var templates = new FakeAgentTemplate { Instructions = "Template.", ToolIds = ["template-tool"] }.AsCollection();
        var agent = LinkedAgent(new AIStandardAgentConfig { Instructions = "Site.", AllowedToolIds = ["site-tool"] });
        agent.TemplateId = templateId;

        var config = agent.GetEffectiveStandardConfig(templates)!;

        config.Instructions.ShouldBe("Site.");
        config.AllowedToolIds.ShouldBe(["site-tool"]);
    }

    [Fact]
    public void GetEffectiveStandardConfig_ForAnOrchestratedAgent_IsNull()
    {
        var agent = new AIAgent
        {
            Alias = "pipeline",
            Name = "Pipeline",
            AgentType = AIAgentType.Orchestrated,
            Config = new AIOrchestratedAgentConfig(),
        };

        agent.GetEffectiveStandardConfig(new FakeAgentTemplate().AsCollection()).ShouldBeNull();
    }

    [Fact]
    public void StarterPrompts_AreTheTemplatesUntilTheSiteSetsItsOwn()
    {
        var templates = new FakeAgentTemplate { StarterPrompts = [new() { Prompt = "Template starter" }] }.AsCollection();
        var agent = LinkedAgent(new AIStandardAgentConfig());

        agent.GetEffectiveStarterPrompts(templates).Select(p => p.Prompt).ShouldBe(["Template starter"]);

        agent.StarterPrompts = [new() { Prompt = "Site starter" }];
        agent.GetEffectiveStarterPrompts(templates).Select(p => p.Prompt).ShouldBe(["Site starter"]);
    }

    [Fact]
    public void StarterPrompts_FromTheTemplate_AreHeldToTheAgentLimits()
    {
        var tooLong = new string('x', 201);
        var templates = new FakeAgentTemplate
        {
            StarterPrompts = [.. new[] { "One", tooLong, "Two", "Three", "Four", "Five" }.Select(p => new AIStarterPrompt { Prompt = p })],
        }.AsCollection();
        var agent = LinkedAgent(new AIStandardAgentConfig());

        agent.GetEffectiveStarterPrompts(templates).Select(p => p.Prompt).ShouldBe(["One", "Two", "Three", "Four"]);
    }

    [Fact]
    public void StarterPrompts_OfAnAgentThatIsNotLinked_AreItsOwn()
    {
        var templates = new FakeAgentTemplate { StarterPrompts = [new() { Prompt = "Template starter" }] }.AsCollection();
        var agent = LinkedAgent(new AIStandardAgentConfig());
        agent.TemplateId = null;

        agent.GetEffectiveStarterPrompts(templates).ShouldBeEmpty();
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
}
