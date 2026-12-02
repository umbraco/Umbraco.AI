using Shouldly;

using Umbraco.AI.Agent.Core.Templates;

using Xunit;

namespace Umbraco.AI.Agent.Tests.Unit.Templates;

public class AIAgentTemplateBaseTests
{
    [AIAgentTemplate("test-reviewer", "Test Reviewer", Description = "Reviews things.", Icon = "icon-search")]
    private sealed class DecoratedTemplate : AIAgentTemplateBase
    {
        public override string Instructions => "Review.";

        public static string Read(string name) => ReadEmbeddedResource<DecoratedTemplate>(name);
    }

    private sealed class UndecoratedTemplate : AIAgentTemplateBase
    {
        public override string Instructions => "Review.";
    }

    [Fact]
    public void Constructor_ReadsMetadataFromAttribute()
    {
        var template = new DecoratedTemplate();

        template.Id.ShouldBe("test-reviewer");
        template.Name.ShouldBe("Test Reviewer");
        template.Description.ShouldBe("Reviews things.");
        template.Icon.ShouldBe("icon-search");
    }

    [Fact]
    public void Defaults_AreEmpty()
    {
        var template = new DecoratedTemplate();

        template.ToolIds.ShouldBeEmpty();
        template.ToolScopeIds.ShouldBeEmpty();
        template.KnowledgeSetIds.ShouldBeEmpty();
        template.StarterPrompts.ShouldBeEmpty();
        template.DefaultSurfaceIds.ShouldBeEmpty();
        template.OutputSchema.ShouldBeNull();
    }

    [Fact]
    public void Constructor_WithoutAttribute_Throws()
    {
        var ex = Should.Throw<InvalidOperationException>(() => new UndecoratedTemplate());

        ex.Message.ShouldContain(nameof(AIAgentTemplateAttribute));
    }

    [Fact]
    public void ReadEmbeddedResource_ByEnding_ReturnsContent()
    {
        DecoratedTemplate.Read("TestTemplateInstructions.md").ShouldContain("You review pages.");
    }

    [Fact]
    public void ReadEmbeddedResource_ByFullName_ReturnsContent()
    {
        var fullName = typeof(DecoratedTemplate).Assembly.GetManifestResourceNames()
            .Single(n => n.EndsWith("TestTemplateInstructions.md", StringComparison.Ordinal));

        DecoratedTemplate.Read(fullName).ShouldContain("You review pages.");
    }

    [Fact]
    public void ReadEmbeddedResource_Missing_Throws()
    {
        var ex = Should.Throw<InvalidOperationException>(() => DecoratedTemplate.Read("Nope.md"));

        ex.Message.ShouldContain("Nope.md");
    }
}
