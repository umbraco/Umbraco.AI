using Microsoft.Extensions.Logging.Abstractions;

using Moq;

using Shouldly;

using Umbraco.AI.Core.Contexts.KnowledgeSets;
using Umbraco.AI.Prompt.Core.Prompts;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Notifications;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Sync;

using Xunit;

namespace Umbraco.AI.Prompt.Tests.Unit.Prompts;

/// <summary>
/// On upgrade to opt-in knowledge sets, prompts that existed before the upgrade get every installed set, once.
/// </summary>
public class AIPromptKnowledgeSetSeedTests
{
    private static readonly DateTime Cutoff = new(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);

    private readonly Dictionary<string, string?> _keyValues = new();
    private readonly List<AIPrompt> _prompts = [];
    private readonly List<AIPrompt> _saved = [];
    private readonly Mock<IKeyValueService> _keyValueService = new();
    private readonly Mock<IAIPromptUnrestrictedWriter> _writer = new();
    private RuntimeLevel _level = RuntimeLevel.Run;
    private ServerRole _role = ServerRole.Single;
    private bool _failReads;
    private string[] _installedSets = ["engage", "commerce"];

    public AIPromptKnowledgeSetSeedTests()
    {
        _keyValueService.Setup(x => x.GetValue(It.IsAny<string>()))
            .Returns((string key) => _keyValues.GetValueOrDefault(key));
        _keyValueService.Setup(x => x.SetValue(It.IsAny<string>(), It.IsAny<string>()))
            .Callback((string key, string value) => _keyValues[key] = value);
        _writer.Setup(x => x.SavePromptUnrestrictedAsync(It.IsAny<AIPrompt>(), It.IsAny<CancellationToken>()))
            .Callback((AIPrompt a, CancellationToken _) => _saved.Add(a))
            .ReturnsAsync((AIPrompt a, CancellationToken _) => a);
    }

    [Fact]
    public async Task Start_WithPendingSeed_GivesEmptyPromptsFromBeforeTheUpgradeEverySet()
    {
        PendingSeed();
        var old = Existing(created: Cutoff.AddDays(-1));

        await StartAsync();

        _saved.ShouldHaveSingleItem().ShouldBe(old);
        old.KnowledgeSetIds.ShouldBe(["engage", "commerce"]);
        _keyValues[AIPromptKnowledgeSetSeedNotificationHandler.PromptStateKey].ShouldBe(AIPromptKnowledgeSetSeedNotificationHandler.Done);
    }

    [Fact]
    public async Task Start_WithPendingSeed_LeavesOtherPromptsAlone()
    {
        PendingSeed();
        Existing(created: Cutoff.AddMinutes(1)); // created after the upgrade
        Existing(created: Cutoff.AddDays(-1), knowledgeSetIds: ["forms"]); // already chose

        await StartAsync();

        _saved.ShouldBeEmpty();
    }

    [Fact]
    public async Task SecondStart_ChangesNothing()
    {
        PendingSeed();
        Existing(created: Cutoff.AddDays(-1));
        await StartAsync();
        _saved.Clear();
        Existing(created: Cutoff.AddDays(-2));

        await StartAsync();

        _saved.ShouldBeEmpty();
    }

    [Fact]
    public async Task Start_WithNoSeedRecorded_ChangesNothing()
    {
        Existing(created: Cutoff.AddDays(-1));

        await StartAsync();

        _saved.ShouldBeEmpty();
        _keyValues.ShouldBeEmpty();
    }

    [Fact]
    public async Task Start_WithNoKnowledgeSetsInstalled_SavesNothingAndFinishes()
    {
        PendingSeed();
        _installedSets = [];
        Existing(created: Cutoff.AddDays(-1));

        await StartAsync();

        _saved.ShouldBeEmpty();
        _keyValues[AIPromptKnowledgeSetSeedNotificationHandler.PromptStateKey].ShouldBe(AIPromptKnowledgeSetSeedNotificationHandler.Done);
    }

    [Theory]
    [InlineData(RuntimeLevel.Upgrade, ServerRole.Single)]
    [InlineData(RuntimeLevel.Run, ServerRole.Subscriber)]
    public async Task Start_BeforeTheSiteRunsOrOnASubscriber_Waits(RuntimeLevel level, ServerRole role)
    {
        PendingSeed();
        _level = level;
        _role = role;
        Existing(created: Cutoff.AddDays(-1));

        await StartAsync();

        _saved.ShouldBeEmpty();
        _keyValues[AIPromptKnowledgeSetSeedNotificationHandler.PromptStateKey].ShouldNotBe(AIPromptKnowledgeSetSeedNotificationHandler.Done);
    }

    [Fact]
    public async Task Start_WhenOneSaveFails_SeedsTheRestAndFinishes()
    {
        PendingSeed();
        var failing = Existing(created: Cutoff.AddDays(-2));
        var ok = Existing(created: Cutoff.AddDays(-1));
        _writer.Setup(x => x.SavePromptUnrestrictedAsync(failing, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("invalid"));

        await Should.NotThrowAsync(StartAsync);

        _saved.ShouldHaveSingleItem().ShouldBe(ok);

        // Not retried: a retry would also refill items an admin has emptied on purpose since.
        _keyValues[AIPromptKnowledgeSetSeedNotificationHandler.PromptStateKey].ShouldBe(AIPromptKnowledgeSetSeedNotificationHandler.Done);
    }

    [Fact]
    public async Task Start_WhenReadingFails_KeepsTheSeedPendingForTheNextStart()
    {
        PendingSeed();
        _failReads = true;

        await Should.NotThrowAsync(StartAsync);

        _keyValues[AIPromptKnowledgeSetSeedNotificationHandler.PromptStateKey].ShouldNotBe(AIPromptKnowledgeSetSeedNotificationHandler.Done);
    }

    [Fact]
    public void RecordCutoff_DoesNotMoveAPendingCutoffOrRestartAFinishedSeed()
    {
        var first = AIPromptKnowledgeSetSeedNotificationHandler.RecordCutoff(_keyValueService.Object, Cutoff);
        var again = AIPromptKnowledgeSetSeedNotificationHandler.RecordCutoff(_keyValueService.Object, Cutoff.AddDays(1));
        _keyValues[AIPromptKnowledgeSetSeedNotificationHandler.PromptStateKey] = AIPromptKnowledgeSetSeedNotificationHandler.Done;
        AIPromptKnowledgeSetSeedNotificationHandler.RecordCutoff(_keyValueService.Object, Cutoff.AddDays(2));

        first.ShouldBe(Cutoff);
        again.ShouldBe(Cutoff);
        _keyValues[AIPromptKnowledgeSetSeedNotificationHandler.PromptStateKey].ShouldBe(AIPromptKnowledgeSetSeedNotificationHandler.Done);
    }

    private void PendingSeed()
        => AIPromptKnowledgeSetSeedNotificationHandler.RecordCutoff(_keyValueService.Object, Cutoff);

    private AIPrompt Existing(DateTime created, IReadOnlyList<string>? knowledgeSetIds = null)
    {
        var prompt = new AIPrompt
        {
            Alias = $"prompt-{_prompts.Count}",
            Name = "Prompt",
            Instructions = "Do it",
            KnowledgeSetIds = knowledgeSetIds ?? [],
            DateCreated = created,
        };
        _prompts.Add(prompt);
        return prompt;
    }

    private Task StartAsync()
    {
        var runtimeState = Mock.Of<IRuntimeState>(x => x.Level == _level);
        var roles = Mock.Of<IServerRoleAccessor>(x => x.CurrentServerRole == _role);
        var reader = new Mock<IAIPromptUnrestrictedReader>();
        reader.Setup(x => x.GetPromptsUnrestrictedAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => _failReads ? throw new InvalidOperationException("db down") : _prompts.ToList());
        var sets = new AIKnowledgeSetCollection(() => _installedSets
            .Select(id => Mock.Of<IAIKnowledgeSet>(s => s.Id == id && s.Name == id))
            .ToList());

        var handler = new AIPromptKnowledgeSetSeedNotificationHandler(
            runtimeState,
            roles,
            _keyValueService.Object,
            sets,
            reader.Object,
            _writer.Object,
            NullLogger<AIPromptKnowledgeSetSeedNotificationHandler>.Instance);

        return handler.HandleAsync(new UmbracoApplicationStartedNotification(false), CancellationToken.None);
    }
}
