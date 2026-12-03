using System.Text.Json;

using Microsoft.Extensions.AI;

using Moq;

using Shouldly;

using Umbraco.AI.Agent.Core.Agents;
using Umbraco.AI.Agent.Core.Templates;
using Umbraco.AI.Core.Security;
using Umbraco.AI.Core.Tools;
using Umbraco.AI.Core.Versioning;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Security;

using Xunit;

namespace Umbraco.AI.Agent.Tests.Unit.Agents;

/// <summary>
/// The template rules <see cref="AIAgentService"/> applies when saving an agent.
/// </summary>
public class AIAgentServiceTemplateTests
{
    private const string TemplateId = "seo-reviewer";

    private readonly Mock<IAIAgentRepository> _repository = new();
    private readonly AIAgentService _service;

    public AIAgentServiceTemplateTests()
    {
        _repository
            .Setup(r => r.SaveAsync(It.IsAny<AIAgent>(), It.IsAny<Guid?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((AIAgent agent, Guid? _, CancellationToken _) => agent);

        _service = new AIAgentService(
            _repository.Object,
            Mock.Of<IAIEntityVersionService>(),
            null!, // IAIAgentFactory
            null!, // IAGUIStreamingService
            null!, // IAGUIContextConverter
            null!, // IAGUIMessageConverter
            new AIToolCollection(() => []),
            null!, // IAIProfileService
            null!, // IAIGuardrailService
            null!, // IAIContextService
            Mock.Of<IEventAggregator>(),
            new AIPermissionService(Mock.Of<IBackOfficeSecurityAccessor>()),
            null, // IBackOfficeSecurityAccessor
            null, // ILoggerFactory
            new AIAgentTemplateCollection(() => [new FakeTemplate()]));
    }

    [Fact]
    public async Task SaveAgentAsync_ChangingTemplateIdOfExistingAgent_Throws()
    {
        var stored = LinkedAgent();
        StoreExisting(stored);

        var changed = LinkedAgent(stored.Id);
        changed.TemplateId = null;

        var ex = await Should.ThrowAsync<InvalidOperationException>(() => _service.SaveAgentAsync(changed));

        ex.Message.ShouldContain("can't be changed");
        _repository.Verify(r => r.SaveAsync(It.IsAny<AIAgent>(), It.IsAny<Guid?>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task SaveAgentAsync_LinkingAnExistingUnlinkedAgent_Throws()
    {
        var stored = LinkedAgent();
        stored.TemplateId = null;
        StoreExisting(stored);

        await Should.ThrowAsync<InvalidOperationException>(() => _service.SaveAgentAsync(LinkedAgent(stored.Id)));
    }

    [Fact]
    public async Task SaveAgentUnrestrictedAsync_ChangingTemplateId_IsAllowed()
    {
        // A Deploy import carries the template link as exported.
        var stored = LinkedAgent();
        stored.TemplateId = null;
        StoreExisting(stored);

        var saved = await _service.SaveAgentUnrestrictedAsync(LinkedAgent(stored.Id));

        saved.TemplateId.ShouldBe(TemplateId);
    }

    [Fact]
    public async Task SaveAgentUnrestrictedAsync_NewAgentWithUninstalledTemplate_IsAllowed()
    {
        // A Deploy import into an environment without the template's package keeps the link.
        var agent = LinkedAgent();
        agent.TemplateId = "not-installed";

        var saved = await _service.SaveAgentUnrestrictedAsync(agent);

        saved.TemplateId.ShouldBe("not-installed");
    }

    [Fact]
    public async Task SaveAgentAsync_NewAgentWithUninstalledTemplate_Throws()
    {
        var agent = LinkedAgent();
        agent.TemplateId = "not-installed";

        var ex = await Should.ThrowAsync<AIAgentTemplateNotInstalledException>(() => _service.SaveAgentAsync(agent));

        ex.TemplateId.ShouldBe("not-installed");
    }

    [Fact]
    public async Task SaveAgentAsync_BlankTemplateId_IsStoredAsNotLinked()
    {
        var agent = LinkedAgent();
        agent.TemplateId = "  ";

        var saved = await _service.SaveAgentAsync(agent);

        saved.TemplateId.ShouldBeNull();
    }

    [Fact]
    public async Task SaveAgentAsync_LinkedAgent_RemovesListItemsTheTemplateSupplies()
    {
        var agent = LinkedAgent();
        agent.Config = new AIStandardAgentConfig
        {
            AllowedToolIds = ["template-tool", "site-tool"],
            AllowedToolScopeIds = ["CONTENT-READ", "search"],
            KnowledgeSetIds = ["seo-guidelines", "site-knowledge"],
        };

        var saved = await _service.SaveAgentAsync(agent);

        var config = (AIStandardAgentConfig)saved.Config!;
        config.AllowedToolIds.ShouldBe(["site-tool"]);
        config.AllowedToolScopeIds.ShouldBe(["search"]);
        config.KnowledgeSetIds.ShouldBe(["site-knowledge"]);
    }

    [Fact]
    public async Task SaveAgentUnrestrictedAsync_OrchestratedAgentWithTemplate_Throws()
    {
        var agent = new AIAgent
        {
            Alias = "pipeline",
            Name = "Pipeline",
            AgentType = AIAgentType.Orchestrated,
            TemplateId = TemplateId,
        };

        var ex = await Should.ThrowAsync<InvalidOperationException>(() => _service.SaveAgentUnrestrictedAsync(agent));

        ex.Message.ShouldContain("Only standard agents");
    }

    [Fact]
    public async Task GetAgentForUseAsync_WhenTheTemplateIsNotInstalled_Throws()
    {
        var orphan = LinkedAgent();
        orphan.TemplateId = "removed-template";
        StoreExisting(orphan);

        var ex = await Should.ThrowAsync<AIAgentTemplateNotInstalledException>(() => _service.GetAgentForUseAsync(orphan.Id));

        ex.TemplateId.ShouldBe("removed-template");
    }

    [Fact]
    public async Task GetAgentForUseAsync_WhenTheTemplateIsInstalled_ReturnsTheAgent()
    {
        var linked = LinkedAgent();
        StoreExisting(linked);

        (await _service.GetAgentForUseAsync(linked.Id)).ShouldBeSameAs(linked);
    }

    [Fact]
    public async Task RunAgentAsync_WhenTheTemplateIsNotInstalled_Throws()
    {
        var orphan = LinkedAgent();
        orphan.TemplateId = "removed-template";
        orphan.IsActive = true;
        StoreExisting(orphan);

        await Should.ThrowAsync<AIAgentTemplateNotInstalledException>(
            () => _service.RunAgentAsync(orphan.Id, [new ChatMessage(ChatRole.User, "Hello")], new AIAgentExecutionOptions(), CancellationToken.None));
    }

    [Fact]
    public async Task GetAgentsBySurfaceAsync_PassesTheInstalledTemplatesToTheQuery()
    {
        _repository
            .Setup(r => r.GetBySurfaceAsync("copilot", It.IsAny<IReadOnlyCollection<Guid>?>(), It.IsAny<IReadOnlyCollection<string>?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

        await _service.GetAgentsBySurfaceAsync("copilot");

        _repository.Verify(r => r.GetBySurfaceAsync(
            "copilot",
            It.IsAny<IReadOnlyCollection<Guid>?>(),
            It.Is<IReadOnlyCollection<string>?>(ids => ids != null && ids.SequenceEqual(new[] { TemplateId })),
            It.IsAny<CancellationToken>()));
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    [InlineData(null, false)]
    public async Task GetAgentsPagedAsync_LeavesOutMissingTemplates_OnlyForActiveLists(bool? isActive, bool filtered)
    {
        _repository
            .Setup(r => r.GetPagedAsync(
                It.IsAny<int>(), It.IsAny<int>(), It.IsAny<string?>(), It.IsAny<Guid?>(), It.IsAny<string?>(), It.IsAny<bool?>(),
                It.IsAny<AIAgentType?>(), It.IsAny<IReadOnlyCollection<Guid>?>(), It.IsAny<IReadOnlyCollection<string>?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(([], 0));

        await _service.GetAgentsPagedAsync(0, 10, isActive: isActive);

        _repository.Verify(r => r.GetPagedAsync(
            0, 10, null, null, null, isActive, null,
            It.IsAny<IReadOnlyCollection<Guid>?>(),
            It.Is<IReadOnlyCollection<string>?>(ids => (ids != null) == filtered),
            It.IsAny<CancellationToken>()));
    }

    private void StoreExisting(AIAgent agent)
        => _repository
            .Setup(r => r.GetByIdAsync(agent.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(agent);

    private static AIAgent LinkedAgent(Guid? id = null)
        => new(id ?? Guid.NewGuid())
        {
            Alias = "seo",
            Name = "SEO",
            AgentType = AIAgentType.Standard,
            TemplateId = TemplateId,
            Config = new AIStandardAgentConfig(),
        };

    private sealed class FakeTemplate : IAIAgentTemplate
    {
        public string Id => TemplateId;
        public string Name => "SEO Reviewer";
        public string? Description => null;
        public string? Icon => null;
        public string Instructions => "Review pages.";
        public IReadOnlyList<string> ToolIds => ["template-tool"];
        public IReadOnlyList<string> ToolScopeIds => ["content-read"];
        public IReadOnlyList<string> KnowledgeSetIds => ["seo-guidelines"];
        public IReadOnlyList<AIStarterPrompt> StarterPrompts => [];
        public JsonElement? OutputSchema => null;
        public IReadOnlyList<string> DefaultSurfaceIds => [];
    }
}
