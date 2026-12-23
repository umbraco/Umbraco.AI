using System.Data.Common;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

using Moq;

using NUnit.Framework;

using Shouldly;

using Umbraco.AI.Agent.Conversations.Core.Access;
using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Conversations.Core.Projects;
using Umbraco.AI.Agent.Conversations.Persistence;
using Umbraco.AI.Agent.Conversations.Persistence.Conversations;
using Umbraco.AI.Agent.Conversations.Persistence.Projects;
using Umbraco.AI.Core.Contexts.ResourceTypes;
using Umbraco.AI.Core.EditableModels;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Persistence.EFCore.Scoping;
using Umbraco.Cms.Tests.Common.Testing;
using Umbraco.Cms.Tests.Integration.Testing;
using Umbraco.Extensions;

using Level = Umbraco.AI.Agent.Conversations.Core.Access.AIConversationAccessLevel;
using Mode = Umbraco.AI.Agent.Conversations.Core.Conversations.AIConversationShareScopeMode;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Integration;

/// <summary>
/// What a run asks the store, on SQLite: who may send (the same answer as the access service, for at most one
/// query more than reading the chat), and whose turn a collaborator may redo.
/// </summary>
[TestFixture]
[UmbracoTest(Database = UmbracoTestOptions.Database.NewEmptyPerTest)]
internal sealed class RunAccessStorageTests : UmbracoIntegrationTest
{
    public enum Caller
    {
        Starter,
        ProjectOwner,
        ProjectCollaborator,
        ProjectViewer,
        ChatCollaborator,
        ChatViewer,
        Stranger,
    }

    private readonly Dictionary<Caller, Guid> _users = Enum.GetValues<Caller>().ToDictionary(c => c, _ => Guid.NewGuid());
    private readonly CommandCounter _commands = new();

    private EFCoreAIConversationRepository _conversations = null!;
    private EFCoreAIConversationShareRepository _chatShares = null!;
    private EFCoreAIProjectRepository _projects = null!;
    private EFCoreAIProjectShareRepository _shares = null!;
    private AIConversationAccessService _access = null!;

    protected override void SetUpTestConfiguration(IConfigurationBuilder configBuilder)
    {
        base.SetUpTestConfiguration(configBuilder);

        configBuilder.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Tests:Database:DatabaseType"] = "Sqlite",
            ["Tests:Database:PrepareThreadCount"] = "4",
            ["Tests:Database:SchemaDatabaseCount"] = "4",
            ["Tests:Database:EmptyDatabasesCount"] = "2",
        });
    }

    protected override void CustomTestSetup(IUmbracoBuilder builder)
    {
        base.CustomTestSetup(builder);

        builder.Services.AddUmbracoDbContext<UmbracoAIConversationsDbContext>(
            (options, connectionString, providerName, _) =>
            {
                UmbracoAIConversationsDbContext.ConfigureProvider(options, connectionString, providerName);
                options.AddInterceptors(_commands);
            },
            shareUmbracoConnection: true);
    }

    [SetUp]
    public async Task CreateStores()
    {
        await using (var db = CreateDbContext())
        {
            await db.Database.MigrateAsync();
        }

        var scopes = GetRequiredService<IEFCoreScopeProvider<UmbracoAIConversationsDbContext>>();
        var serializer = Mock.Of<IAIEditableModelSerializer>();
        var resourceTypes = new AIContextResourceTypeCollection(() => []);
        _conversations = new EFCoreAIConversationRepository(scopes, new AIConversationEntityFactory(serializer, resourceTypes));
        _chatShares = new EFCoreAIConversationShareRepository(scopes);
        _projects = new EFCoreAIProjectRepository(scopes, new AIProjectFactory(serializer, resourceTypes));
        _shares = new EFCoreAIProjectShareRepository(scopes);
        _access = new AIConversationAccessService(_conversations, _chatShares, _projects, _shares);
    }

    [Test]
    public async Task ARunIsAllowedExactlyWhereTheAccessServiceSaysCollaboratorOrOwner(
        [Values] bool inProject,
        [Values] bool starterLeft)
    {
        var chat = await CreateChatAsync(inProject, starterLeft);

        foreach (var (caller, userKey) in _users)
        {
            var expected = await _access.GetConversationAccessAsync(chat, userKey);

            var found = await CoordinatorFor(userKey).FindConversationAsync(chat);

            (found?.Access ?? Level.None).ShouldBe(expected >= Level.Collaborator ? expected : Level.None, caller.ToString());
        }
    }

    [Test]
    public async Task CheckingAMemberCostsOneQueryMoreThanReadingTheChat_AndTheOwnersOwnChatNone()
    {
        var chat = await CreateChatAsync(inProject: true, starterLeft: false);
        var ownChat = await CreateChatAsync(inProject: false, starterLeft: false);
        var read = await CountAsync(() => _conversations.GetByIdAsync(chat));

        (await CountAsync(() => CoordinatorFor(_users[Caller.ProjectCollaborator]).FindConversationAsync(chat))).ShouldBe(read + 1);
        (await CountAsync(() => CoordinatorFor(_users[Caller.Starter]).FindConversationAsync(ownChat))).ShouldBe(read);
    }

    [Test]
    public async Task ACollaboratorRedoesOnlyTheirOwnTurn()
    {
        var chat = await CreateChatAsync(inProject: true, starterLeft: false);
        var member = _users[Caller.ProjectCollaborator];

        (await _conversations.GetLastUserMessageSenderAsync(chat)).ShouldBe(_users[Caller.Starter]);
        await Should.ThrowAsync<AIConversationTruncateForbiddenException>(
            () => _conversations.DeleteMessagesAfterLastUserMessageAsync(chat, member));
        await Should.ThrowAsync<InvalidOperationException>(
            () => _conversations.DeleteMessagesAfterLastUserMessageAsync(chat, _users[Caller.ProjectViewer]));

        await _conversations.AddMessagesAsync(chat, [Message("user", member), Message("assistant")]);

        (await _conversations.GetLastUserMessageSenderAsync(chat)).ShouldBe(member);
        (await _conversations.DeleteMessagesAfterLastUserMessageAsync(chat, member)).ShouldBe(1);
    }

    private async Task<Guid> CreateChatAsync(bool inProject, bool starterLeft)
    {
        var starter = _users[Caller.Starter];
        Guid? project = null;
        if (inProject)
        {
            var owner = _users[Caller.ProjectOwner];
            project = (await _projects.SaveAsync(new AIProject { Name = "P", UserKey = owner }, _ => { })).Id;
            await ShareProjectAsync(project.Value, _users[Caller.ProjectCollaborator], Mode.Collaborative);
            await ShareProjectAsync(project.Value, _users[Caller.ProjectViewer], Mode.Live);
            await ShareProjectAsync(project.Value, starter, Mode.Collaborative);
        }

        var chat = (await _conversations.CreateAsync(
            new AIConversation { UserKey = starter, ProjectId = project, Title = "Chat" })).Id;
        await _conversations.AddMessagesAsync(chat, [Message("user", starter), Message("assistant")]);
        if (project is { } left && starterLeft)
        {
            await _shares.RevokeAsync(left, _users[Caller.ProjectOwner], starter);
        }

        // A chat share is made by whoever has the owner's controls.
        var sharer = inProject && starterLeft ? _users[Caller.ProjectOwner] : starter;
        foreach (var (caller, mode) in new[] { (Caller.ChatCollaborator, Mode.Collaborative), (Caller.ChatViewer, Mode.Live) })
        {
            (await _chatShares.SaveAsync(new AIConversationShare
            {
                ConversationId = chat,
                SharedByUserKey = sharer,
                SharedWithUserKey = _users[caller],
                ScopeMode = mode,
            })).ShouldNotBeNull();
        }

        return chat;
    }

    private async Task ShareProjectAsync(Guid project, Guid user, Mode mode)
        => (await _shares.SaveAsync(new AIProjectShare
        {
            ProjectId = project,
            SharedByUserKey = _users[Caller.ProjectOwner],
            SharedWithUserKey = user,
            ScopeMode = mode,
        })).ShouldNotBeNull();

    private static AIMessage Message(string role, Guid? sender = null)
        => new() { Id = Guid.NewGuid(), Role = role, ContentJson = "{}", SenderUserKey = sender };

    private AIConversationRunCoordinator CoordinatorFor(Guid userKey)
    {
        var user = new Mock<IUser>();
        user.Setup(x => x.Key).Returns(userKey);
        var accessor = new Mock<IBackOfficeSecurityAccessor>();
        accessor.Setup(x => x.BackOfficeSecurity!.CurrentUser).Returns(user.Object);
        return new AIConversationRunCoordinator(
            _conversations,
            Mock.Of<IAIConversationRunLock>(),
            accessor.Object,
            Mock.Of<IUserService>(),
            NullLogger<AIConversationRunCoordinator>.Instance);
    }

    private async Task<int> CountAsync(Func<Task> action)
    {
        var before = _commands.Count;
        await action();
        return _commands.Count - before;
    }

    private UmbracoAIConversationsDbContext CreateDbContext()
        => GetRequiredService<IDbContextFactory<UmbracoAIConversationsDbContext>>().CreateDbContext();

    private sealed class CommandCounter : DbCommandInterceptor
    {
        private int _count;

        public int Count => _count;

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref _count);
            return ValueTask.FromResult(result);
        }
    }
}
