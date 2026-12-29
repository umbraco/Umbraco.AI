using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

using Moq;

using Shouldly;

using Umbraco.AI.Agent.Conversations.Core;
using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Conversations.Core.Projects;
using Umbraco.AI.Agent.Conversations.Web.Api.Management.Conversations.Mapping;
using Umbraco.AI.Agent.Copilot.Workspace.Web.Hubs;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Mapping;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Notifications;
using Umbraco.Cms.Core.Scoping;

using Xunit;

using Level = Umbraco.AI.Agent.Conversations.Core.Access.AIConversationAccessLevel;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Hubs;

// The list handler with the real connection map, send queues and queue; users, access, the chat list and the
// hub's clients are fakes. Nobody watches anything unless a test says so.
public class CopilotWorkspaceHubListHandlerTests
{
    private const string Conversation = "conversationChanged";
    private const string Project = "projectChanged";
    private const string Removed = "accessRemoved";

    private readonly HubFixture _hub = new();
    private readonly HubSink _sink = new();
    private readonly ManualClock _clock = new();
    private readonly Dictionary<(Guid Project, Guid User), Level> _projectLevels = [];
    private readonly Mock<IAIConversationRepository> _repository = new();
    private readonly List<AIConversationShare> _chatShares = [];
    private readonly List<AIProjectShare> _projectShares = [];
    private readonly CopilotWorkspaceHubConnections _connections =
        new(NullLogger<CopilotWorkspaceHubConnections>.Instance);
    private readonly CopilotWorkspaceHubMembers _members;
    private readonly CopilotWorkspaceHubBroadcaster _broadcaster;
    private readonly CopilotWorkspaceQueues _queues;
    private readonly CopilotWorkspaceHubListHandler _handler;
    private readonly Guid _chat = Guid.NewGuid();
    private readonly Guid _project = Guid.NewGuid();
    private Guid? _chatProject;

    public CopilotWorkspaceHubListHandlerTests()
    {
        _chatProject = _project;

        _hub.Access
            .Setup(a => a.GetProjectAccessAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid project, Guid user, CancellationToken _) => _projectLevels.GetValueOrDefault((project, user)));

        _hub.Users.Setup(u => u.GetAsync(It.IsAny<IEnumerable<Guid>>()))
            .ReturnsAsync((IEnumerable<Guid> keys) => keys.Select(_hub.User).OfType<IUser>().ToList());

        // Who each is shared with. The chat is in the project; its starter and the project's owner are nobody here
        // unless a test connects them with access, which is a share row as far as the audience goes.
        _repository.Setup(r => r.GetByIdAsync(_chat, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => new AIConversation { Id = _chat, ProjectId = _chatProject });
        var chatShares = new Mock<IAIConversationShareRepository>();
        chatShares.Setup(r => r.GetActiveByConversationAsync(_chat, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => _chatShares.ToList());
        var projects = new Mock<IAIProjectRepository>();
        projects.Setup(r => r.GetByIdAsync(_project, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AIProject { Id = _project, Name = "Project" });
        var projectShares = new Mock<IAIProjectShareRepository>();
        projectShares.Setup(r => r.GetActiveByProjectAsync(_project, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => _projectShares.ToList());

        var mapper = new UmbracoMapper(
            new MapDefinitionCollection(() => new IMapDefinition[] { new ConversationMapDefinition() }),
            Mock.Of<ICoreScopeProvider>(),
            NullLogger<UmbracoMapper>.Instance);
        var access = new CopilotWorkspaceHubAccess(
            _hub.Users.Object,
            new ServiceCollection()
                .AddScoped(_ => _hub.Access.Object)
                .AddSingleton(_hub.Conversations.Object)
                .AddSingleton<IUmbracoMapper>(mapper)
                .AddSingleton(new AIConversationListReader(_repository.Object))
                .AddSingleton(new AIConversationAudienceReader(
                    _repository.Object, chatShares.Object, projects.Object, projectShares.Object))
                .BuildServiceProvider()
                .GetRequiredService<IServiceScopeFactory>());

        _members = new CopilotWorkspaceHubMembers(access, _clock);
        _broadcaster = new CopilotWorkspaceHubBroadcaster(_connections, _members, _sink.Context);
        _queues = new CopilotWorkspaceQueues(
            _connections,
            access,
            _members,
            _broadcaster,
            _hub.Users.Object,
            _clock,
            NullLogger<CopilotWorkspaceQueues>.Instance);
        _handler = new CopilotWorkspaceHubListHandler(
            _connections,
            _broadcaster,
            _members,
            access,
            _queues,
            NullLogger<CopilotWorkspaceHubListHandler>.Instance);
    }

    // A user with one open connection, named after the person, watching nothing.
    private Guid Connected(string connectionId, Level? chat = null, Level? project = null, params string[] more)
    {
        var key = _hub.AddUser(connectionId);
        _hub.Grant(_chat, key, chat ?? Level.None);
        _projectLevels[(_project, key)] = project ?? Level.None;
        if (chat is not null and not Level.None)
        {
            ShareChat(key);
        }

        if (project is not null and not Level.None)
        {
            _projectShares.Add(new AIProjectShare { ProjectId = _project, SharedWithUserKey = key });
        }

        foreach (var id in more.Prepend(connectionId))
        {
            _connections.TryAdd(id, key, () => { });
        }

        return key;
    }

    private void ShareChat(Guid userKey)
        => _chatShares.Add(new AIConversationShare { ConversationId = _chat, SharedWithUserKey = userKey });

    private async Task SettleAsync()
    {
        for (var i = 0; i < 3; i++)
        {
            await _broadcaster.WhenIdleAsync().WaitAsync(TimeSpan.FromSeconds(10));
            await _queues.WhenIdleAsync().WaitAsync(TimeSpan.FromSeconds(10));
            await _connections.WhenIdleAsync().WaitAsync(TimeSpan.FromSeconds(10));
        }
    }

    private IReadOnlyList<object> Got(string connectionId, string method)
        => _sink.Sent.Where(s => s.ConnectionId == connectionId && s.Method == method).Select(s => s.Message).ToList();

    private string[] Receivers(string method)
        => _sink.Sent.Where(s => s.Method == method).Select(s => s.ConnectionId).Order().ToArray();

    private AIConversationSavedNotification Saved(AIConversationSaveChange change, Guid? projectId = null)
        => new(new AIConversation { Id = _chat, ProjectId = projectId }, new EventMessages()) { Change = change };

    private void ListHas(Guid userKey, AIConversation? row)
        => _repository
            .Setup(r => r.GetPagedAsync(
                userKey,
                0,
                1,
                It.Is<AIConversationListQuery>(q => q.ProjectId == _project && q.ConversationId == _chat),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => row is null ? ([], 0) : ([row], 1));

    private AIConversation Row(Guid starter, Level access, bool pinned = false, bool shared = false)
        => new()
        {
            Id = _chat,
            ProjectId = _project,
            UserKey = starter,
            Title = "Plan",
            Access = access,
            IsPinned = pinned,
            HasActiveShares = shared,
        };

    // --- A new chat in a project ---

    [Fact]
    public async Task ANewProjectChatIsAnnouncedToTheProjectsOwnerAndCollaboratorsOnly()
    {
        var starter = Connected("starter", project: Level.Collaborator, more: "starter-2");
        var owner = Connected("owner", project: Level.Owner);
        var viewer = Connected("viewer", project: Level.Viewer);
        var stranger = Connected("stranger");
        foreach (var user in new[] { starter, owner, viewer, stranger })
        {
            ListHas(user, Row(starter, Level.Collaborator));
        }

        _handler.Handle(Saved(AIConversationSaveChange.Created, _project));
        await SettleAsync();

        Receivers(Project).ShouldBe(["owner", "starter", "starter-2"]);
    }

    [Fact]
    public async Task TheNewChatIsSentAsEachRecipientsOwnListHasIt()
    {
        var starter = Connected("starter", project: Level.Collaborator);
        var owner = Connected("owner", project: Level.Owner);
        ListHas(starter, Row(starter, Level.Owner, pinned: true, shared: true));
        ListHas(owner, Row(starter, Level.Collaborator, shared: true));

        _handler.Handle(Saved(AIConversationSaveChange.Created, _project));
        await SettleAsync();

        var theirs = (CopilotWorkspaceProjectChangedMessage)Got("starter", Project).Single();
        var others = (CopilotWorkspaceProjectChangedMessage)Got("owner", Project).Single();
        theirs.Change.ShouldBe("conversationAdded");
        theirs.ProjectId.ShouldBe(_project);
        theirs.Conversation!.ShouldSatisfyAllConditions(
            c => c.Access.ShouldBe("Owner"),
            c => c.IsPinned.ShouldBeTrue(),
            c => c.HasActiveShares.ShouldBeTrue(),
            c => c.StartedByName.ShouldBe("starter"),
            c => c.ProjectId.ShouldBe(_project));
        others.Conversation!.ShouldSatisfyAllConditions(
            c => c.Access.ShouldBe("Collaborator"),
            c => c.IsPinned.ShouldBeFalse(),
            c => c.HasActiveShares.ShouldBeFalse());
    }

    [Fact]
    public async Task ARecipientWhoseListNoLongerHasTheChatIsToldNothing()
    {
        var starter = Connected("starter", project: Level.Collaborator);
        ListHas(starter, null);

        _handler.Handle(Saved(AIConversationSaveChange.Created, _project));
        await SettleAsync();

        _sink.Sent.ShouldBeEmpty();
    }

    [Fact]
    public async Task ANewChatOutsideAProjectIsNotAnnounced()
    {
        Connected("starter", Level.Owner);

        _handler.Handle(Saved(AIConversationSaveChange.Created));
        await SettleAsync();

        _sink.Sent.ShouldBeEmpty();
    }

    [Fact]
    public async Task ALaterSaveThatChangesNothingShownSendsNothing()
    {
        Connected("owner", Level.Owner, Level.Owner);

        _handler.Handle(Saved(AIConversationSaveChange.None, _project));
        await SettleAsync();

        _sink.Sent.ShouldBeEmpty();
    }

    // --- Title and attachments ---

    [Theory]
    [InlineData((int)AIConversationSaveChange.Title, "title")]
    [InlineData((int)AIConversationSaveChange.Attachments, "attachments")]
    [InlineData((int)AIConversationSaveChange.Archived, "archive")]
    public async Task AChangedChatGoesToItsOwnerAndCollaboratorsOnly(int change, string expected)
    {
        Connected("owner", Level.Owner);
        Connected("member", Level.Collaborator);
        Connected("viewer", Level.Viewer);
        Connected("stranger");

        _handler.Handle(Saved((AIConversationSaveChange)change, _project));
        await SettleAsync();

        Receivers(Conversation).ShouldBe(["member", "owner"]);
        Got("member", Conversation).Single()
            .ShouldBe(new CopilotWorkspaceConversationChangedMessage(_chat, expected));
    }

    [Theory]
    [InlineData((int)AIConversationSaveChange.Title)]
    [InlineData((int)AIConversationSaveChange.Attachments)]
    public async Task APrivateChatsChangeNeitherReachesNorAsksAboutAnUnrelatedUser(int change)
    {
        _chatProject = null;
        Connected("owner", Level.Owner);
        var unrelated = Connected("unrelated");

        _handler.Handle(Saved((AIConversationSaveChange)change));
        await SettleAsync();

        Receivers(Conversation).ShouldBe(["owner"]);
        _hub.Access.Verify(
            a => a.GetConversationAccessAsync(_chat, unrelated, It.IsAny<CancellationToken>()), Times.Never);
        _hub.Users.Verify(u => u.GetAsync(unrelated), Times.Never);
    }

    // --- Members ---

    [Fact]
    public async Task ARevokedMemberGetsAccessRemovedAndTheRestGetMembers()
    {
        Connected("owner", Level.Owner);
        var removed = Connected("removed", more: "removed-2");
        Connected("stranger");

        _handler.Handle(new AIConversationMembersChangedNotification(_chat, [removed], new EventMessages()));
        await SettleAsync();

        Receivers(Removed).ShouldBe(["removed", "removed-2"]);
        Got("removed", Removed).Single().ShouldBe(new CopilotWorkspaceAccessRemovedMessage(_chat, null));
        Receivers(Conversation).ShouldBe(["owner"]);
    }

    // Someone removed from a project who still has the chat through a share of it is not in the removed list.
    [Fact]
    public async Task SomeoneWithADirectShareLeftIsNotToldTheChatIsGoneWhenRemovedFromTheProject()
    {
        Connected("direct", Level.Collaborator);
        var removed = Connected("removed", Level.Collaborator);

        _handler.Handle(new AIProjectMembersChangedNotification(_project, [removed], new EventMessages()));
        await SettleAsync();

        Got("removed", Removed).Single().ShouldBe(new CopilotWorkspaceAccessRemovedMessage(null, _project));
        Receivers(Removed).ShouldBe(["removed"]);
    }

    [Fact]
    public async Task ADowngradedMemberIsToldToReadAgainAndAnotherViewerIsNot()
    {
        Connected("owner", Level.Owner);
        var downgraded = Connected("downgraded", Level.Viewer);
        Connected("viewer", Level.Viewer);

        _handler.Handle(new AIConversationMembersChangedNotification(_chat, [], new EventMessages())
        {
            ChangedUserKeys = [downgraded],
        });
        await SettleAsync();

        Receivers(Conversation).ShouldBe(["downgraded", "owner"]);
        Receivers(Removed).ShouldBeEmpty();
    }

    [Fact]
    public async Task ADowngradedProjectMemberIsToldToReadAgainAndAnotherViewerIsNot()
    {
        Connected("owner", project: Level.Owner);
        var downgraded = Connected("downgraded", project: Level.Viewer);
        Connected("viewer", project: Level.Viewer);
        Connected("stranger");

        _handler.Handle(new AIProjectMembersChangedNotification(_project, [], new EventMessages())
        {
            ChangedUserKeys = [downgraded],
        });
        await SettleAsync();

        Receivers(Project).ShouldBe(["downgraded", "owner"]);
        ((CopilotWorkspaceProjectChangedMessage)Got("downgraded", Project).Single()).Change.ShouldBe("members");
    }

    [Fact]
    public async Task ANewMemberIsToldAtOnceEvenAfterARefusalWasKept()
    {
        var added = Connected("added");
        await _members.IsMemberAsync(_chat, added, CancellationToken.None);
        _hub.Grant(_chat, added, Level.Collaborator);
        ShareChat(added);

        _handler.Handle(new AIConversationShareCreatedNotification(
            new AIConversationShare { ConversationId = _chat, SharedWithUserKey = added },
            new AIConversation { Id = _chat },
            new EventMessages()));
        await SettleAsync();

        Receivers(Conversation).ShouldBe(["added"]);
    }

    [Fact]
    public async Task ANewProjectMemberAndTheOthersGetMembers()
    {
        Connected("owner", project: Level.Owner);
        var added = Connected("added", project: Level.Collaborator);
        Connected("stranger");

        _handler.Handle(new AIProjectShareCreatedNotification(
            new AIProjectShare { ProjectId = _project, SharedWithUserKey = added },
            new AIProject { Id = _project, Name = "Project" },
            new EventMessages()));
        await SettleAsync();

        Receivers(Project).ShouldBe(["added", "owner"]);
    }

    [Theory]
    [InlineData("conversation members")]
    [InlineData("project members")]
    [InlineData("conversation deleted")]
    [InlineData("project deleted")]
    [InlineData("conversation moved")]
    public async Task ALossOfAccessIsSeenAtOnce(string change)
    {
        var user = Connected("member", Level.Collaborator);
        await _members.IsMemberAsync(_chat, user, CancellationToken.None);
        _hub.Grant(_chat, user, Level.None);

        switch (change)
        {
            case "conversation members":
                _handler.Handle(new AIConversationMembersChangedNotification(_chat, [user], new EventMessages()));
                break;
            case "project members":
                _handler.Handle(new AIProjectMembersChangedNotification(_project, [user], new EventMessages()));
                break;
            case "conversation deleted":
                _handler.Handle(new AIConversationDeletedNotification(_chat, new EventMessages()));
                break;
            case "conversation moved":
                _handler.Handle(Saved(AIConversationSaveChange.Moved));
                break;
            default:
                _handler.Handle(new AIProjectDeletedNotification(_project, new EventMessages()));
                break;
        }

        (await _members.IsMemberAsync(_chat, user, CancellationToken.None)).ShouldBe(false);
    }

    [Fact]
    public async Task ADowngradedMemberWithNoShareLeftIsStillToldToReadAgain()
    {
        var downgraded = Connected("downgraded");
        _hub.Grant(_chat, downgraded, Level.Viewer);

        _handler.Handle(new AIConversationMembersChangedNotification(_chat, [], new EventMessages())
        {
            ChangedUserKeys = [downgraded],
        });
        await SettleAsync();

        Receivers(Conversation).ShouldBe(["downgraded"]);
    }

    [Fact]
    public async Task AFailedAudienceReadStillTellsThoseNamedAndTheNextChangeStillGoesOut()
    {
        Connected("owner", Level.Owner);
        var downgraded = Connected("downgraded", Level.Viewer);
        _repository.SetupSequence(r => r.GetByIdAsync(_chat, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Database is away"))
            .ReturnsAsync(new AIConversation { Id = _chat });

        _handler.Handle(new AIConversationMembersChangedNotification(_chat, [], new EventMessages())
        {
            ChangedUserKeys = [downgraded],
        });
        await SettleAsync();

        Receivers(Conversation).ShouldBe(["downgraded"]);

        _handler.Handle(Saved(AIConversationSaveChange.Title));
        await SettleAsync();

        Receivers(Conversation).ShouldBe(["downgraded", "owner"]);
    }

    [Fact]
    public async Task ANewProjectShareDropsARefusalThatWasKept()
    {
        var added = Connected("added");
        await _members.IsMemberAsync(_chat, added, CancellationToken.None);
        _hub.Grant(_chat, added, Level.Collaborator);

        _handler.Handle(new AIProjectShareCreatedNotification(
            new AIProjectShare { ProjectId = _project, SharedWithUserKey = added },
            new AIProject { Id = _project, Name = "Project" },
            new EventMessages()));

        (await _members.IsMemberAsync(_chat, added, CancellationToken.None)).ShouldBe(true);
    }

    [Fact]
    public async Task SeveralChangesWaitingForASlowTabBecomeOneMessage()
    {
        Connected("owner", Level.Owner);
        _sink.Stalled["owner"] = new TaskCompletionSource();

        for (var i = 0; i < 40; i++)
        {
            _handler.Handle(Saved(AIConversationSaveChange.Title));
        }

        await _broadcaster.WhenIdleAsync().WaitAsync(TimeSpan.FromSeconds(10));
        _sink.Stalled["owner"].SetResult();
        await SettleAsync();

        Got("owner", Conversation).Count.ShouldBeInRange(1, 2);
    }

    // --- Move ---

    // The chat is now in _project, or in none. Members and Everyone are who could open it before.
    private AIConversationSavedNotification Moved(
        bool intoProject,
        IReadOnlyList<Guid> members,
        IReadOnlyList<Guid> everyone)
    {
        _chatProject = intoProject ? _project : null;
        var saving = new AIConversationSavingNotification(new AIConversation { Id = _chat }, new EventMessages());
        new CopilotWorkspaceHubAudience(members, everyone).WriteTo(saving.State);
        return Saved(AIConversationSaveChange.Moved, _chatProject).WithStateFrom(saving);
    }

    // What one connection was told, in any order.
    private string[] Told(string connectionId)
        => _sink.Sent
            .Where(s => s.ConnectionId == connectionId)
            .Select(s => s.Message switch
            {
                CopilotWorkspaceConversationChangedMessage m => $"{s.Method}:{m.Change}",
                CopilotWorkspaceProjectChangedMessage m => $"{s.Method}:{m.Change}",
                _ => s.Method,
            })
            .Order()
            .ToArray();

    [Fact]
    public async Task AChatMovedIntoAProjectIsAddedForThoseWhoGainItAndNobodyElse()
    {
        var starter = Connected("starter", Level.Owner, Level.Collaborator);
        var direct = Connected("direct", Level.Collaborator);
        var both = Connected("both", Level.Collaborator, Level.Collaborator);
        var directViewer = Connected("direct-viewer", Level.Viewer);
        var owner = Connected("owner", Level.Collaborator, Level.Owner);
        var member = Connected("member", Level.Collaborator, Level.Collaborator);
        Connected("viewer", Level.Viewer, Level.Viewer);
        Connected("stranger");
        foreach (var user in new[] { starter, direct, both, directViewer, owner, member })
        {
            ListHas(user, Row(starter, Level.Collaborator));
        }

        _handler.Handle(Moved(true, [starter, direct, both], [starter, direct, both, directViewer]));
        await SettleAsync();

        Told("owner").ShouldBe(["projectChanged:conversationAdded"]);
        Told("member").ShouldBe(["projectChanged:conversationAdded"]);
        Told("starter").ShouldBe(["conversationChanged:project"]);
        Told("direct").ShouldBe(["conversationChanged:project"]);
        Told("both").ShouldBe(["conversationChanged:project"]);
        Told("direct-viewer").ShouldBeEmpty();
        Told("viewer").ShouldBeEmpty();
        Told("stranger").ShouldBeEmpty();
    }

    [Fact]
    public async Task AChatMovedOutOfAProjectIsRemovedFromThoseWhoLoseItAndADirectShareKeepsIt()
    {
        var starter = Connected("starter", Level.Owner);
        var owner = Connected("owner", more: "owner-2");
        var viewer = Connected("viewer");
        var direct = Connected("direct", Level.Collaborator);
        var lowered = Connected("lowered", Level.Viewer);
        var directViewer = Connected("direct-viewer", Level.Viewer);
        Connected("stranger");

        _handler.Handle(Moved(
            false, [starter, owner, direct, lowered], [starter, owner, direct, lowered, viewer, directViewer]));
        await SettleAsync();

        Receivers(Removed).ShouldBe(["owner", "owner-2", "viewer"]);
        Got("owner", Removed).Single().ShouldBe(new CopilotWorkspaceAccessRemovedMessage(_chat, null));
        Told("owner").ShouldBe(["accessRemoved"]);
        Told("starter").ShouldBe(["conversationChanged:project"]);
        Told("direct").ShouldBe(["conversationChanged:project"]);
        Told("lowered").ShouldBe(["conversationChanged:project"]);
        Told("direct-viewer").ShouldBeEmpty();
        Told("stranger").ShouldBeEmpty();
    }

    // The old project's people are only known from the note taken before the move.
    [Fact]
    public async Task AChatMovedBetweenProjectsTellsBothSides()
    {
        var starter = Connected("starter", Level.Owner, Level.Collaborator);
        var leaves = Connected("leaves");
        var joins = Connected("joins", Level.Collaborator, Level.Collaborator);
        var wasViewer = Connected("was-viewer", Level.Collaborator, Level.Collaborator);
        ListHas(joins, Row(starter, Level.Collaborator));
        ListHas(wasViewer, Row(starter, Level.Collaborator));

        _handler.Handle(Moved(true, [starter, leaves], [starter, leaves, wasViewer]));
        await SettleAsync();

        Told("starter").ShouldBe(["conversationChanged:project"]);
        Told("leaves").ShouldBe(["accessRemoved"]);
        Told("joins").ShouldBe(["projectChanged:conversationAdded"]);
        Told("was-viewer").ShouldBe(["projectChanged:conversationAdded"]);
    }

    [Fact]
    public async Task AMoveDropsTheQueuedMessagesOfThoseWhoLostTheChat()
    {
        var loses = Connected("loses", Level.Collaborator);
        var stays = Connected("stays", Level.Collaborator);
        await QueueDuringARunAsync((loses, "loses"), (stays, "stays"));
        _hub.Grant(_chat, loses, Level.None);

        _handler.Handle(Moved(false, [loses, stays], [loses, stays]));
        await SettleAsync();
        _hub.Grant(_chat, loses, Level.Collaborator);

        (await QueuedSendersAsync()).ShouldBe(["stays"]);
    }

    // The note couldn't be taken: who lost it isn't known, but the queue and the new members still are.
    [Fact]
    public async Task AMoveWithoutANoteStillAddsItAndDropsQueuedMessages()
    {
        var loses = Connected("loses", Level.Collaborator);
        var joins = Connected("joins", Level.Collaborator, Level.Collaborator);
        ListHas(joins, Row(joins, Level.Collaborator));
        await QueueDuringARunAsync((loses, "loses"));
        _hub.Grant(_chat, loses, Level.None);
        var before = _sink.Sent.Count;

        _handler.Handle(Saved(AIConversationSaveChange.Moved, _project));
        await SettleAsync();
        _hub.Grant(_chat, loses, Level.Collaborator);

        _sink.Sent.Skip(before).Where(s => s.Method == Project).Select(s => s.ConnectionId).ShouldBe(["joins"]);
        (await QueuedSendersAsync()).ShouldBeEmpty();
    }

    // --- A project's name and attachments ---

    private AIProjectSavedNotification ProjectSaved(AIProjectSaveChange change)
        => new(new AIProject { Id = _project, Name = "Project" }, new EventMessages()) { Change = change };

    [Theory]
    [InlineData((int)AIProjectSaveChange.Name, "title")]
    [InlineData((int)AIProjectSaveChange.Attachments, "attachments")]
    public async Task AChangedProjectGoesToItsOwnerAndCollaboratorsOnly(int change, string expected)
    {
        Connected("owner", project: Level.Owner);
        Connected("member", project: Level.Collaborator);
        Connected("viewer", project: Level.Viewer);
        Connected("chat-only", Level.Collaborator);
        Connected("stranger");

        _handler.Handle(ProjectSaved((AIProjectSaveChange)change));
        await SettleAsync();

        Receivers(Project).ShouldBe(["member", "owner"]);
        Got("member", Project).Single().ShouldBe(new CopilotWorkspaceProjectChangedMessage(_project, expected));
        _sink.Sent.Count.ShouldBe(2);
    }

    [Fact]
    public async Task ARenameWithNewAttachmentsSaysBoth()
    {
        Connected("owner", project: Level.Owner);

        _handler.Handle(ProjectSaved(AIProjectSaveChange.Name | AIProjectSaveChange.Attachments));
        await SettleAsync();

        Told("owner").ShouldBe(["projectChanged:attachments", "projectChanged:title"]);
    }

    [Fact]
    public async Task AProjectSaveThatChangesNothingShownSendsNothing()
    {
        Connected("owner", project: Level.Owner);

        _handler.Handle(ProjectSaved(AIProjectSaveChange.None));
        await SettleAsync();

        _sink.Sent.ShouldBeEmpty();
    }

    // --- Delete ---

    private AIConversationDeletedNotification ChatDeleted(IReadOnlyList<Guid> members, IReadOnlyList<Guid> everyone)
    {
        var deleting = new AIConversationDeletingNotification(_chat, new EventMessages());
        new CopilotWorkspaceHubAudience(members, everyone).WriteTo(deleting.State);
        return new AIConversationDeletedNotification(_chat, new EventMessages()).WithStateFrom(deleting);
    }

    [Fact]
    public async Task ADeletedChatIsGoneForEveryoneWhoCouldOpenIt()
    {
        var owner = Connected("owner");
        var viewer = Connected("viewer");
        Connected("stranger");

        _handler.Handle(ChatDeleted([owner], [owner, viewer]));
        await SettleAsync();

        Receivers(Conversation).ShouldBe(["owner"]);
        Got("owner", Conversation).Single()
            .ShouldBe(new CopilotWorkspaceConversationChangedMessage(_chat, "deleted"));
        Receivers(Removed).ShouldBe(["owner", "viewer"]);
        Got("viewer", Removed).Single().ShouldBe(new CopilotWorkspaceAccessRemovedMessage(_chat, null));
    }

    [Fact]
    public async Task ADeletedProjectIsGoneForEveryoneWhoCouldOpenIt()
    {
        var owner = Connected("owner");
        var viewer = Connected("viewer");
        Connected("stranger");
        var deleting = new AIProjectDeletingNotification(_project, new EventMessages());
        new CopilotWorkspaceHubAudience([owner], [owner, viewer]).WriteTo(deleting.State);

        _handler.Handle(new AIProjectDeletedNotification(_project, new EventMessages()).WithStateFrom(deleting));
        await SettleAsync();

        Receivers(Project).ShouldBe(["owner"]);
        ((CopilotWorkspaceProjectChangedMessage)Got("owner", Project).Single()).Change.ShouldBe("deleted");
        Got("viewer", Removed).Single().ShouldBe(new CopilotWorkspaceAccessRemovedMessage(null, _project));
    }

    // --- A connection that can't be written to ---

    [Fact]
    public async Task ASlowOrFailingConnectionHoldsUpNeitherTheChangeNorTheOthers()
    {
        var removed = new[] { Connected("slow"), Connected("broken"), Connected("well") };
        _sink.Stalled["slow"] = new TaskCompletionSource();
        _sink.Failing.Add("broken");

        _handler.Handle(new AIConversationMembersChangedNotification(_chat, removed, new EventMessages()));
        SpinWait.SpinUntil(() => _sink.Sent.Count > 0, TimeSpan.FromSeconds(10));

        Receivers(Removed).ShouldBe(["well"]);
        _sink.Stalled["slow"].SetResult();
        await SettleAsync();
        Receivers(Removed).ShouldBe(["slow", "well"]);
    }

    [Fact]
    public void AHandlerThatCannotWorkDoesNotThrow()
    {
        Connected("owner", Level.Owner);

        Should.NotThrow(() => _handler.Handle(
            new AIConversationMembersChangedNotification(_chat, null!, new EventMessages())));
    }

    // --- Queued messages ---

    private async Task<CopilotWorkspaceQueuedRun> QueueDuringARunAsync(params (Guid User, string Connection)[] senders)
    {
        var run = _queues.Start(_chat, Guid.NewGuid(), []);
        foreach (var (user, connection) in senders)
        {
            _queues.Add(_chat, user, connection, connection, new CopilotWorkspaceQueueItem(Guid.NewGuid(), "Hi"));
        }

        await SettleAsync();
        return run;
    }

    private async Task<string[]> QueuedSendersAsync()
        => (await _queues.GetStateAsync(_chat, CancellationToken.None)).Queue.Select(q => q.SenderName).ToArray();

    [Theory]
    [InlineData("conversation")]
    [InlineData("project")]
    public async Task ARemovedMembersQueuedMessageIsTakenOutForThoseWatching(string scope)
    {
        var owner = Connected("owner", Level.Owner);
        var removed = Connected("removed", Level.Collaborator);
        var stays = Connected("stays", Level.Collaborator);
        _connections.Watch("owner", _chat);
        await QueueDuringARunAsync((removed, "removed"), (stays, "stays"));
        _hub.Grant(_chat, removed, Level.None);
        var before = _sink.Sent.Count;

        if (scope == "conversation")
        {
            _handler.Handle(new AIConversationMembersChangedNotification(_chat, [removed], new EventMessages()));
        }
        else
        {
            _handler.Handle(new AIProjectMembersChangedNotification(_project, [removed], new EventMessages()));
        }

        await SettleAsync();

        _sink.Sent.Skip(before)
            .Where(s => s.ConnectionId == "owner")
            .Select(s => s.Message)
            .OfType<CopilotWorkspaceQueueChangedMessage>()
            .Last()
            .Queue.Select(q => q.SenderName).ShouldBe(["stays"]);
    }

    [Fact]
    public async Task ADowngradedMembersQueuedMessageIsDropped()
    {
        var downgraded = Connected("downgraded", Level.Collaborator);
        await QueueDuringARunAsync((downgraded, "downgraded"));
        _hub.Grant(_chat, downgraded, Level.Viewer);

        _handler.Handle(new AIProjectMembersChangedNotification(_project, [], new EventMessages())
        {
            ChangedUserKeys = [downgraded],
        });
        await SettleAsync();
        _hub.Grant(_chat, downgraded, Level.Collaborator);

        (await QueuedSendersAsync()).ShouldBeEmpty();
    }

    [Fact]
    public async Task ADeletedChatsQueueIsDropped()
    {
        var member = Connected("member", Level.Collaborator);
        await QueueDuringARunAsync((member, "member"));
        _hub.Grant(_chat, member, Level.None);

        _handler.Handle(ChatDeleted([member], [member]));
        await SettleAsync();
        _hub.Grant(_chat, member, Level.Collaborator);

        (await QueuedSendersAsync()).ShouldBeEmpty();
    }
}
