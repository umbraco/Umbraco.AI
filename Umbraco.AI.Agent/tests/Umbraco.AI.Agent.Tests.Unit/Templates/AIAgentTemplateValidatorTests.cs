using Moq;

using Shouldly;

using Umbraco.AI.Agent.Core.Agents;
using Umbraco.AI.Agent.Core.Templates;
using Umbraco.AI.Core.Contexts.KnowledgeSets;
using Umbraco.AI.Core.Tools;
using Umbraco.AI.Core.Tools.Scopes;

using Xunit;

namespace Umbraco.AI.Agent.Tests.Unit.Templates;

public class AIAgentTemplateValidatorTests
{
    private sealed class FakeTemplate : IAIAgentTemplate
    {
        public string Id { get; init; } = "seo-reviewer";
        public string Name { get; init; } = "SEO Reviewer";
        public string? Description { get; init; }
        public string? Icon { get; init; }
        public string Instructions { get; init; } = "Review pages for SEO.";
        public IReadOnlyList<string> ToolIds { get; init; } = [];
        public IReadOnlyList<string> ToolScopeIds { get; init; } = [];
        public IReadOnlyList<string> KnowledgeSetIds { get; init; } = [];
        public IReadOnlyList<AIStarterPrompt> StarterPrompts { get; init; } = [];
        public System.Text.Json.JsonElement? OutputSchema { get; init; }
        public IReadOnlyList<string> DefaultSurfaceIds { get; init; } = [];
    }

    private static AIAgentTemplateValidator CreateValidator(params IAIAgentTemplate[] templates)
    {
        var tool = new Mock<IAITool>();
        tool.SetupGet(t => t.Id).Returns("get-content");
        var scope = new Mock<IAIToolScope>();
        scope.SetupGet(s => s.Id).Returns("content-read");
        var knowledgeSet = new Mock<IAIKnowledgeSet>();
        knowledgeSet.SetupGet(k => k.Id).Returns("seo-guidelines");

        return new AIAgentTemplateValidator(
            new AIAgentTemplateCollection(() => templates),
            new AIToolCollection(() => [tool.Object]),
            new AIToolScopeCollection(() => [scope.Object]),
            new AIKnowledgeSetCollection(() => [knowledgeSet.Object]));
    }

    [Fact]
    public void GetWarnings_ValidTemplate_ReturnsNone()
    {
        var template = new FakeTemplate
        {
            ToolIds = ["get-content"],
            ToolScopeIds = ["CONTENT-READ"],
            KnowledgeSetIds = ["seo-guidelines"],
            StarterPrompts = [new AIStarterPrompt { Prompt = "Review this page" }],
        };

        CreateValidator(template).GetWarnings(template).ShouldBeEmpty();
    }

    [Fact]
    public void GetWarnings_UnknownReferences_ReportsEach()
    {
        var template = new FakeTemplate
        {
            ToolIds = ["missing-tool"],
            ToolScopeIds = ["missing-scope"],
            KnowledgeSetIds = ["missing-set"],
        };

        var warnings = CreateValidator(template).GetWarnings(template);

        warnings.Count.ShouldBe(3);
        warnings.ShouldContain(w => w.Contains("Tool 'missing-tool'"));
        warnings.ShouldContain(w => w.Contains("Tool scope 'missing-scope'"));
        warnings.ShouldContain(w => w.Contains("Knowledge set 'missing-set'"));
    }

    [Fact]
    public void GetWarnings_EmptyInstructions_Warns()
    {
        var template = new FakeTemplate { Instructions = "  " };

        CreateValidator(template).GetWarnings(template).ShouldHaveSingleItem().ShouldContain("no instructions");
    }

    [Fact]
    public void GetWarnings_TooManyStarterPrompts_Warns()
    {
        var template = new FakeTemplate
        {
            StarterPrompts = Enumerable.Range(1, 5).Select(i => new AIStarterPrompt { Prompt = $"Prompt {i}" }).ToList(),
        };

        CreateValidator(template).GetWarnings(template).ShouldHaveSingleItem().ShouldContain("5 starter prompts");
    }

    [Fact]
    public void GetWarnings_OverlongStarterPrompt_Warns()
    {
        var template = new FakeTemplate
        {
            StarterPrompts = [new AIStarterPrompt { Prompt = new string('a', 201) }],
        };

        CreateValidator(template).GetWarnings(template).ShouldHaveSingleItem().ShouldContain("longer than 200");
    }

    [Fact]
    public void GetWarnings_DuplicateId_WarnsOnlyTheTemplateNotUsed()
    {
        var first = new FakeTemplate { Id = "seo-reviewer" };
        var second = new FakeTemplate { Id = "SEO-Reviewer" };
        var validator = CreateValidator(first, second);

        validator.GetWarnings(first).ShouldBeEmpty();
        validator.GetWarnings(second).ShouldHaveSingleItem().ShouldContain("same ID");
    }

    [Fact]
    public void GetWarnings_IsCachedPerTemplate()
    {
        var template = new FakeTemplate { Instructions = "" };
        var validator = CreateValidator(template);

        validator.GetWarnings(template).ShouldBeSameAs(validator.GetWarnings(template));
    }
}
