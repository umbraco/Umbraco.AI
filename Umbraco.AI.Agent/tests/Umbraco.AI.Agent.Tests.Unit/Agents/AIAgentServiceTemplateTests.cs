using System.Text.Json;

using Microsoft.Extensions.AI;

using Moq;

using Shouldly;

using Umbraco.AI.Agent.Core.Agents;
using Umbraco.AI.Agent.Core.Templates;
using Umbraco.AI.Agent.Tests.Unit.Templates;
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

    private static readonly JsonElement TemplateSchema = JsonDocument.Parse("""{"type":"object","title":"template"}""").RootElement;

    private readonly Mock<IAIAgentRepository> _repository = new();
    private readonly Mock<IAIEntityVersionService> _versions = new();
    private readonly Mock<IEventAggregator> _events = new();
    private readonly AIAgentService _service;

    public AIAgentServiceTemplateTests()
    {
        _repository
            .Setup(r => r.SaveAsync(It.IsAny<AIAgent>(), It.IsAny<Guid?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((AIAgent agent, Guid? _, CancellationToken _) => agent);

        _service = new AIAgentService(
            _repository.Object,
            _versions.Object,
            null!, // IAIAgentFactory
            null!, // IAGUIStreamingService
            null!, // IAGUIContextConverter
            null!, // IAGUIMessageConverter
            new AIToolCollection(() => []),
            null!, // IAIProfileService
            null!, // IAIGuardrailService
            null!, // IAIContextService
            _events.Object,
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

    [Fact]
    public async Task DetachAgentFromTemplateAsync_WritesTheCombinedValuesIntoTheAgentAndClearsTheLink()
    {
        var agent = LinkedAgent();
        agent.Config = new AIStandardAgentConfig
        {
            Instructions = "Site instructions.",
            AllowedToolIds = ["site-tool"],
            AllowedToolScopeIds = ["search"],
            KnowledgeSetIds = ["site-knowledge"],
        };
        StoreExisting(agent);

        var detached = (await _service.DetachAgentFromTemplateAsync(agent.Id)).ShouldNotBeNull();

        detached.TemplateId.ShouldBeNull();
        var config = (AIStandardAgentConfig)detached.Config!;
        config.Instructions.ShouldBe("Review pages.\n\nSite instructions.");
        config.AllowedToolIds.ShouldBe(["template-tool", "site-tool"]);
        config.AllowedToolScopeIds.ShouldBe(["content-read", "search"]);
        config.KnowledgeSetIds.ShouldBe(["seo-guidelines", "site-knowledge"]);
        config.OutputSchema!.Value.GetProperty("title").GetString().ShouldBe("template");
        detached.StarterPrompts.Select(p => p.Prompt).ShouldBe(["Template starter"]);
    }

    [Fact]
    public async Task DetachAgentFromTemplateAsync_KeepsTheSitesOwnStarterPrompts()
    {
        var agent = LinkedAgent();
        agent.StarterPrompts = [new AIStarterPrompt { Prompt = "Site starter" }];
        StoreExisting(agent);

        var detached = (await _service.DetachAgentFromTemplateAsync(agent.Id)).ShouldNotBeNull();

        detached.StarterPrompts.Select(p => p.Prompt).ShouldBe(["Site starter"]);
    }

    [Fact]
    public async Task DetachAgentFromTemplateAsync_WhenTheTemplateIsNotInstalled_KeepsOnlyTheSitesValues()
    {
        var orphan = LinkedAgent();
        orphan.TemplateId = "removed-template";
        orphan.Config = new AIStandardAgentConfig { Instructions = "Site instructions.", AllowedToolScopeIds = ["search"] };
        StoreExisting(orphan);

        var detached = (await _service.DetachAgentFromTemplateAsync(orphan.Id)).ShouldNotBeNull();

        detached.TemplateId.ShouldBeNull();
        var config = (AIStandardAgentConfig)detached.Config!;
        config.Instructions.ShouldBe("Site instructions.");
        config.AllowedToolScopeIds.ShouldBe(["search"]);
        detached.StarterPrompts.ShouldBeEmpty();
    }

    [Fact]
    public async Task DetachAgentFromTemplateAsync_SavesLikeAnEdit_WithNotificationsAndANewVersion()
    {
        // Each read returns a fresh copy, as the EF repository does, so the version is the stored row.
        var agent = LinkedAgent();
        _repository
            .Setup(r => r.GetByIdAsync(agent.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => LinkedAgent(agent.Id));

        await _service.DetachAgentFromTemplateAsync(agent.Id);

        _events.Verify(e => e.PublishAsync(It.IsAny<AIAgentSavingNotification>(), It.IsAny<CancellationToken>()), Times.Once);
        _events.Verify(e => e.PublishAsync(It.IsAny<AIAgentSavedNotification>(), It.IsAny<CancellationToken>()), Times.Once);
        _versions.Verify(
            v => v.SaveVersionAsync(
                It.Is<AIAgent>(a => a.Id == agent.Id && a.TemplateId == TemplateId),
                It.IsAny<Guid?>(),
                It.IsAny<string?>(),
                It.IsAny<CancellationToken>()),
            Times.Once);
        _repository.Verify(r => r.SaveAsync(It.Is<AIAgent>(a => a.TemplateId == null), It.IsAny<Guid?>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task DetachAgentFromTemplateAsync_TemplateWithMorePromptsThanTheLimit_KeepsTheFirstOnes()
    {
        var templates = new FakeAgentTemplate
        {
            Id = TemplateId,
            StarterPrompts = [.. Enumerable.Range(1, 5).Select(i => new AIStarterPrompt { Prompt = $"Starter {i}" })],
        }.AsCollection();
        var service = new AIAgentService(
            _repository.Object,
            _versions.Object,
            null!, // IAIAgentFactory
            null!, // IAGUIStreamingService
            null!, // IAGUIContextConverter
            null!, // IAGUIMessageConverter
            new AIToolCollection(() => []),
            null!, // IAIProfileService
            null!, // IAIGuardrailService
            null!, // IAIContextService
            _events.Object,
            new AIPermissionService(Mock.Of<IBackOfficeSecurityAccessor>()),
            null, // IBackOfficeSecurityAccessor
            null, // ILoggerFactory
            templates);
        var agent = LinkedAgent();
        StoreExisting(agent);

        var detached = (await service.DetachAgentFromTemplateAsync(agent.Id)).ShouldNotBeNull();

        detached.StarterPrompts.Select(p => p.Prompt).ShouldBe(["Starter 1", "Starter 2", "Starter 3", "Starter 4"]);
    }

    [Fact]
    public async Task DetachAgentFromTemplateAsync_AgentThatIsNotLinked_Throws()
    {
        var agent = LinkedAgent();
        agent.TemplateId = null;
        StoreExisting(agent);

        await Should.ThrowAsync<InvalidOperationException>(() => _service.DetachAgentFromTemplateAsync(agent.Id));
        _repository.Verify(r => r.SaveAsync(It.IsAny<AIAgent>(), It.IsAny<Guid?>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task DetachAgentFromTemplateAsync_UnknownAgent_ReturnsNull()
        => (await _service.DetachAgentFromTemplateAsync(Guid.NewGuid())).ShouldBeNull();

    [Fact]
    public async Task RollbackAsync_PastADetach_RestoresTheTemplateLink()
    {
        // Given an agent that was detached, and its version from before
        var current = LinkedAgent();
        current.TemplateId = null;
        StoreExisting(current);
        var beforeDetach = LinkedAgent(current.Id);
        _versions
            .Setup(v => v.GetVersionSnapshotAsync<AIAgent>(current.Id, 1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(beforeDetach);
        var adapter = new AIAgentVersionableEntityAdapter(_service, _versions.Object, _service);

        // When  it's rolled back to that version
        await adapter.RollbackAsync(current.Id, 1);

        // Then  the link is restored
        _repository.Verify(r => r.SaveAsync(It.Is<AIAgent>(a => a.TemplateId == TemplateId), It.IsAny<Guid?>(), It.IsAny<CancellationToken>()), Times.Once);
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
        public IReadOnlyList<AIStarterPrompt> StarterPrompts => [new AIStarterPrompt { Prompt = "Template starter" }];
        public JsonElement? OutputSchema => TemplateSchema;
        public IReadOnlyList<string> DefaultSurfaceIds => [];
    }
}
