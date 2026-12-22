using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

using Moq;

using NUnit.Framework;

using Shouldly;

using Umbraco.AI.Agent.Conversations.Core;
using Umbraco.AI.Agent.Conversations.Core.Access;
using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Conversations.Core.Projects;
using Umbraco.AI.Agent.Conversations.Persistence;
using Umbraco.AI.Agent.Conversations.Persistence.Conversations;
using Umbraco.AI.Agent.Conversations.Persistence.Projects;
using Umbraco.AI.Core.Contexts.ResourceTypes;
using Umbraco.AI.Core.EditableModels;
using Umbraco.Cms.Core.Configuration.Models;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Persistence.EFCore.Scoping;
using Umbraco.Cms.Tests.Common.Testing;
using Umbraco.Cms.Tests.Integration.Testing;
using Umbraco.Extensions;

using Level = Umbraco.AI.Agent.Conversations.Core.Access.AIConversationAccessLevel;
using Mode = Umbraco.AI.Agent.Conversations.Core.Conversations.AIConversationShareScopeMode;
using Result = Umbraco.AI.Agent.Conversations.Core.Conversations.AIConversationTransferResult;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Integration;

/// <summary>
/// Sharing, leaving, stop sharing, handing over and deleting a project on SQLite: what each writes, what each
/// refuses, and what it does to the chats in the project.
/// </summary>
[TestFixture]
[UmbracoTest(Database = UmbracoTestOptions.Database.NewEmptyPerTest)]
internal sealed class ProjectOwnershipStorageTests : UmbracoIntegrationTest
{
    private readonly Guid _owner = Guid.NewGuid();
    private readonly Guid _member = Guid.NewGuid();
    private readonly Guid _third = Guid.NewGuid();

    private EFCoreAIConversationRepository _conversations = null!;
    private EFCoreAIProjectRepository _projects = null!;
    private EFCoreAIProjectShareRepository _shares = null!;
    private AIConversationAccessService _access = null!;
    private Guid _project;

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
                UmbracoAIConversationsDbContext.ConfigureProvider(options, connectionString, providerName),
            shareUmbracoConnection: true);
    }

    [SetUp]
    public async Task CreateProject()
    {
        await using (var db = CreateDbContext())
        {
            await db.Database.MigrateAsync();
        }

        var scopes = GetRequiredService<IEFCoreScopeProvider<UmbracoAIConversationsDbContext>>();
        var serializer = Mock.Of<IAIEditableModelSerializer>();
        var resourceTypes = new AIContextResourceTypeCollection(() => []);
        _conversations = new EFCoreAIConversationRepository(scopes, new AIConversationEntityFactory(serializer, resourceTypes));
        _projects = new EFCoreAIProjectRepository(scopes, new AIProjectFactory(serializer, resourceTypes));
        _shares = new EFCoreAIProjectShareRepository(scopes);
        _access = new AIConversationAccessService(
            _conversations, new EFCoreAIConversationShareRepository(scopes), _projects, _shares);
        _project = (await _projects.SaveAsync(new AIProject { Name = "P", UserKey = _owner }, _ => { })).Id;
    }

    // --- Shares ---

    [Test]
    public async Task ASharedProjectListsItsShare()
    {
        var result = await _shares.SaveAsync(NewShare(_member, Mode.Live));

        result!.Value.WasCreated.ShouldBeTrue();
        AIProjectShare share = (await ActiveAsync()).ShouldHaveSingleItem();
        share.SharedWithUserKey.ShouldBe(_member);
        share.SharedByUserKey.ShouldBe(_owner);
        share.ScopeMode.ShouldBe(Mode.Live);
    }

    [Test]
    public async Task ChangingARoleUpdatesTheShareInPlace()
    {
        await ShareAsync(_member, Mode.Live);

        var result = await _shares.SaveAsync(NewShare(_member, Mode.Collaborative));

        result!.Value.WasCreated.ShouldBeFalse();
        (await ActiveAsync()).ShouldHaveSingleItem().ScopeMode.ShouldBe(Mode.Collaborative);
    }

    [Test]
    public async Task SharingByAUserWhoDoesNotOwnTheProjectWritesNothing()
    {
        AIProjectShare share = NewShare(_third, Mode.Collaborative);
        share.SharedByUserKey = _member;

        (await _shares.SaveAsync(share)).ShouldBeNull();

        (await ActiveAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task SharingWithTheOwnerWritesNothing()
    {
        (await _shares.SaveAsync(NewShare(_owner, Mode.Collaborative))).ShouldBeNull();

        (await ActiveAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task RemovingKeepsTheRowAndASecondRemoveFails()
    {
        await ShareAsync(_member, Mode.Collaborative);

        (await _shares.RevokeAsync(_project, _owner, _member)).ShouldBeTrue();
        (await _shares.RevokeAsync(_project, _owner, _member)).ShouldBeFalse();

        (await ActiveAsync()).ShouldBeEmpty();
        (await AllSharesAsync()).ShouldHaveSingleItem();
    }

    [Test]
    public async Task RemovingByAUserWhoDoesNotOwnTheProjectWritesNothing()
    {
        await ShareAsync(_third, Mode.Collaborative);

        (await _shares.RevokeAsync(_project, _member, _third)).ShouldBeFalse();

        (await ActiveAsync()).ShouldHaveSingleItem();
    }

    // --- Leave and stop sharing ---

    [Test]
    public async Task LeavingRevokesOnlyYourOwnShare()
    {
        await ShareAsync(_member, Mode.Collaborative);
        await ShareAsync(_third, Mode.Collaborative);

        (await _shares.LeaveAsync(_project, _member)).ShouldBe(AIConversationLeaveResult.Left);

        (await ActiveAsync()).ShouldHaveSingleItem().SharedWithUserKey.ShouldBe(_third);
    }

    [Test]
    public async Task TheOwnerCannotLeave()
        => (await _shares.LeaveAsync(_project, _owner)).ShouldBe(AIConversationLeaveResult.IsOwner);

    [Test]
    public async Task LeavingAProjectNotSharedWithYouSaysSo()
        => (await _shares.LeaveAsync(_project, _member)).ShouldBe(AIConversationLeaveResult.NotShared);

    [Test]
    public async Task StopSharingRevokesEveryShare()
    {
        await ShareAsync(_member, Mode.Collaborative);
        await ShareAsync(_third, Mode.Live);

        IReadOnlyList<Guid>? removed = await _shares.RevokeAllAsync(_project, _owner);

        removed.ShouldNotBeNull().ShouldBe([_member, _third], ignoreOrder: true);
        (await ActiveAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task StopSharingByAUserWhoDoesNotOwnTheProjectWritesNothing()
    {
        await ShareAsync(_third, Mode.Collaborative);

        (await _shares.RevokeAllAsync(_project, _member)).ShouldBeNull();

        (await ActiveAsync()).ShouldHaveSingleItem();
    }

    // --- What a member sees ---

    [Test]
    public async Task ACollaboratorTakesPartInAndListsEveryChat()
    {
        Guid chat = await NewChatAsync(_owner);
        await ShareAsync(_member, Mode.Collaborative);

        (await _access.GetConversationAccessAsync(chat, _member)).ShouldBe(Level.Collaborator);
        (await ListAsync(_member)).ShouldBe([chat]);
    }

    [Test]
    public async Task ALiveViewerOnlyViews()
    {
        Guid chat = await NewChatAsync(_owner);
        await ShareAsync(_member, Mode.Live);

        (await _access.GetConversationAccessAsync(chat, _member)).ShouldBe(Level.Viewer);
        (await ListAsync(_member)).ShouldBeEmpty();
        (await _projects.UpdateAttachmentsAsync(_project, _member, _ => { })).ShouldBeNull();
        await Should.ThrowAsync<AIProjectUnavailableException>(() => NewChatAsync(_member));
    }

    [Test]
    public async Task ARemovedMemberLosesEveryChatButTheOnesTheyStarted()
    {
        await ShareAsync(_member, Mode.Collaborative);
        Guid theirs = await NewChatAsync(_member);
        Guid ownersChat = await NewChatAsync(_owner);
        await _conversations.AddMessagesAsync(
            ownersChat, [new AIMessage { Id = Guid.NewGuid(), Role = "user", ContentJson = "{}", SenderUserKey = _owner }]);

        await _shares.RevokeAsync(_project, _owner, _member);

        (await _access.GetConversationAccessAsync(ownersChat, _member)).ShouldBe(Level.None);
        (await _access.GetProjectAccessAsync(_project, _member)).ShouldBe(Level.None);
        (await ListAsync(_member)).ShouldBe([theirs]);
        (await _access.GetConversationAccessAsync(theirs, _member)).ShouldBe(Level.Owner);
    }

    // --- Writes that must hold at the time of the write ---

    [Test]
    public async Task AnAttachmentSaveByARemovedMemberWritesNothing()
    {
        await ShareAsync(_member, Mode.Collaborative);
        await _shares.LeaveAsync(_project, _member);
        var applied = false;

        (await _projects.UpdateAttachmentsAsync(_project, _member, _ => applied = true)).ShouldBeNull();

        applied.ShouldBeFalse();
    }

    [Test]
    public async Task ARemovedMemberCannotStartAChatInTheProject()
    {
        await ShareAsync(_member, Mode.Collaborative);
        await _shares.LeaveAsync(_project, _member);

        await Should.ThrowAsync<AIProjectUnavailableException>(() => NewChatAsync(_member));

        (await ListAsync(_owner)).ShouldBeEmpty();
    }

    [Test]
    public async Task ARemovedMemberCannotMoveAChatIntoTheProject()
    {
        Guid chat = (await _conversations.CreateAsync(new AIConversation { UserKey = _member })).Id;

        await Should.ThrowAsync<AIProjectUnavailableException>(() => _conversations.UpdateAsync(
            new AIConversation { Id = chat, UserKey = _member, ProjectId = _project }, _ => { }));

        (await _conversations.GetByIdAsync(chat))!.ProjectId.ShouldBeNull();
    }

    [Test]
    public async Task ARemovedMemberCanStillRenameAChatAlreadyInTheProject()
    {
        await ShareAsync(_member, Mode.Collaborative);
        Guid chat = await NewChatAsync(_member);
        await _shares.LeaveAsync(_project, _member);

        await _conversations.UpdateAsync(
            new AIConversation { Id = chat, UserKey = _member, ProjectId = _project, Title = "Renamed" }, _ => { });

        (await _conversations.GetByIdAsync(chat))!.Title.ShouldBe("Renamed");
    }

    // --- Delete ---

    [Test]
    public async Task AProjectHoldingAnothersChatIsNotDeletedAndTheChatStaysInIt()
    {
        await ShareAsync(_member, Mode.Collaborative);
        Guid chat = await NewChatAsync(_member);

        (await _projects.DeleteAsync(_project, _owner)).ShouldBe(AIProjectDeleteResult.InUse);

        (await _projects.GetByIdAsync(_project)).ShouldNotBeNull();
        (await _conversations.GetByIdAsync(chat))!.ProjectId.ShouldBe(_project);
        (await ActiveAsync()).ShouldHaveSingleItem();
    }

    [Test]
    public async Task ADeleteByAUserWhoDoesNotOwnTheProjectKeepsIt()
    {
        (await _projects.DeleteAsync(_project, _member)).ShouldBe(AIProjectDeleteResult.NotOwner);

        (await _projects.GetByIdAsync(_project)).ShouldNotBeNull();
    }

    [Test]
    public async Task DeletingASharedProjectWithNoChatsRemovesItsShares()
    {
        await ShareAsync(_member, Mode.Collaborative);

        (await _projects.DeleteAsync(_project, _owner)).ShouldBe(AIProjectDeleteResult.Deleted);

        (await AllSharesAsync()).ShouldBeEmpty();
    }

    // --- Hand over ---

    [Test]
    public async Task HandingOverChangesTheOwnerAndSwapsTheShares()
    {
        await ShareAsync(_member, Mode.Collaborative);

        (await TransferAsync()).ShouldBe(Result.Transferred);

        (await OwnerAsync()).ShouldBe(_member);
        AIProjectShare share = (await ActiveAsync()).ShouldHaveSingleItem();
        share.SharedWithUserKey.ShouldBe(_owner);
        share.SharedByUserKey.ShouldBe(_member);
        share.ScopeMode.ShouldBe(Mode.Collaborative);
        (await AllSharesAsync()).Count.ShouldBe(2);
    }

    [Test]
    public async Task HandingOverAndLeavingLeavesTheOldOwnerNoShare()
    {
        await ShareAsync(_member, Mode.Collaborative);

        await TransferAsync(leave: true);

        (await ActiveAsync()).ShouldBeEmpty();
        (await _access.GetProjectAccessAsync(_project, _owner)).ShouldBe(Level.None);
    }

    [Test]
    public async Task HandingOverLeavesEveryChatWithItsOwnOwnerAndRecords()
    {
        await ShareAsync(_member, Mode.Collaborative);
        AIConversation chat = await _conversations.CreateAsync(
            new AIConversation { UserKey = _owner, ProjectId = _project, ContextIds = [Guid.NewGuid()] });
        await _conversations.AddMessagesAsync(
            chat.Id, [new AIMessage { Id = Guid.NewGuid(), Role = "user", ContentJson = "{}", SenderUserKey = _owner }]);
        // A message from before sharing has no sender. The repository no longer writes one like that.
        await using (var db = CreateDbContext())
        {
            await db.Messages.Where(m => m.ConversationId == chat.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(m => m.SenderUserKey, (Guid?)null));
        }


        await TransferAsync(leave: true);

        AIConversation read = (await _conversations.GetByIdAsync(chat.Id))!;
        read.UserKey.ShouldBe(_owner);
        read.ContextAddedBy.ShouldBeEmpty();
        (await _conversations.GetMessagesAsync(chat.Id)).Single().SenderUserKey.ShouldBeNull();
        (await _access.GetConversationAccessAsync(chat.Id, _member)).ShouldBe(Level.Collaborator);
    }

    [Test]
    public async Task HandingOverRecordsTheOldOwnerOnEveryAttachmentWithNobodyRecorded()
    {
        Guid unrecorded = Guid.NewGuid(), recorded = Guid.NewGuid();
        _project = (await _projects.SaveAsync(
            new AIProject
            {
                Name = "P",
                UserKey = _owner,
                ContextIds = [unrecorded, recorded],
                ContextAddedBy = new Dictionary<Guid, Guid> { [recorded] = _third },
                Resources =
                [
                    new AIAttachedResource { ResourceTypeId = "text", Name = "unrecorded", SortOrder = 0 },
                    new AIAttachedResource { ResourceTypeId = "text", Name = "recorded", SortOrder = 1, AddedByUserKey = _third },
                ],
            },
            _ => { })).Id;
        await ShareAsync(_member, Mode.Collaborative);

        await TransferAsync();

        AIProject read = (await _projects.GetByIdAsync(_project))!;
        read.ContextIds.ShouldBe([unrecorded, recorded]);
        read.ContextAddedBy[unrecorded].ShouldBe(_owner);
        read.ContextAddedBy[recorded].ShouldBe(_third);
        read.Resources.OrderBy(r => r.SortOrder).Select(r => r.AddedByUserKey).ShouldBe([_owner, _third]);
    }

    [Test]
    public async Task AViewerCannotBeMadeOwner()
    {
        await ShareAsync(_member, Mode.Live);

        (await TransferAsync()).ShouldBe(Result.NotCollaborator);

        (await OwnerAsync()).ShouldBe(_owner);
    }

    [Test]
    public async Task ARemovedCollaboratorCannotBeMadeOwner()
    {
        await ShareAsync(_member, Mode.Collaborative);
        await _shares.LeaveAsync(_project, _member);

        (await TransferAsync()).ShouldBe(Result.NotCollaborator);
    }

    [Test]
    public async Task TheOwnerCannotBeMadeOwnerAgain()
        => (await _shares.TransferOwnerAsync(_project, _owner, _owner, leave: true)).ShouldBe(Result.NotCollaborator);

    [Test]
    public async Task ASecondHandOverByTheOldOwnerFails()
    {
        await ShareAsync(_member, Mode.Collaborative);
        await ShareAsync(_third, Mode.Collaborative);
        await TransferAsync();

        (await _shares.TransferOwnerAsync(_project, _owner, _third, leave: false)).ShouldBe(Result.NotOwner);

        (await OwnerAsync()).ShouldBe(_member);
    }

    [Test]
    public async Task AFailedHandOverChangesNothing()
    {
        await ShareAsync(_member, Mode.Collaborative);
        Guid context = Guid.NewGuid();
        await _projects.UpdateAttachmentsAsync(_project, _owner, stored => stored.ContextIds = [context]);
        await using (var db = CreateDbContext())
        {
            // The old owner's share is the last thing inserted.
            await db.Database.ExecuteSqlRawAsync(
                "CREATE TRIGGER failShare BEFORE INSERT ON umbracoAIConversationsProjectShare BEGIN SELECT RAISE(ABORT, 'refused'); END;");
        }

        await Should.ThrowAsync<DbUpdateException>(() => TransferAsync());

        AIProject read = (await _projects.GetByIdAsync(_project))!;
        read.UserKey.ShouldBe(_owner);
        read.ContextAddedBy.ShouldBeEmpty();
        (await ActiveAsync()).ShouldHaveSingleItem().SharedWithUserKey.ShouldBe(_member);
    }

    // --- Helpers ---

    private Task<Result> TransferAsync(bool leave = false)
        => _shares.TransferOwnerAsync(_project, _owner, _member, leave);

    private AIProjectShare NewShare(Guid recipient, Mode mode) => new()
    {
        ProjectId = _project,
        SharedWithUserKey = recipient,
        SharedByUserKey = _owner,
        ScopeMode = mode,
    };

    private Task ShareAsync(Guid recipient, Mode mode) => _shares.SaveAsync(NewShare(recipient, mode));

    private Task<IReadOnlyList<AIProjectShare>> ActiveAsync() => _shares.GetActiveByProjectAsync(_project);

    private async Task<Guid> OwnerAsync() => (await _projects.GetByIdAsync(_project))!.UserKey;

    private async Task<Guid> NewChatAsync(Guid owner)
        => (await _conversations.CreateAsync(new AIConversation { UserKey = owner, ProjectId = _project })).Id;

    private async Task<List<Guid>> ListAsync(Guid userKey)
        => (await _conversations.GetPagedAsync(userKey, 0, 50)).Items.Select(c => c.Id).ToList();

    private async Task<List<AIProjectShareEntity>> AllSharesAsync()
    {
        await using var db = CreateDbContext();
        return await db.ProjectShares.Where(s => s.ProjectId == _project).ToListAsync();
    }

    private UmbracoAIConversationsDbContext CreateDbContext()
    {
        ConnectionStrings connection = GetRequiredService<IOptionsMonitor<ConnectionStrings>>().CurrentValue;
        var options = new DbContextOptionsBuilder<UmbracoAIConversationsDbContext>();
        UmbracoAIConversationsDbContext.ConfigureProvider(options, connection.ConnectionString, connection.ProviderName);
        return new UmbracoAIConversationsDbContext(options.Options);
    }
}
