using System.Data.Common;

using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.AI;

using Moq;

using NUnit.Framework;

using Shouldly;

using Umbraco.AI.Agent.Conversations.Core.Access;
using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Conversations.Core.Projects;
using Umbraco.AI.Agent.Conversations.Persistence;
using Umbraco.AI.Agent.Conversations.Persistence.Conversations;
using Umbraco.AI.Agent.Conversations.Persistence.Projects;
using Umbraco.AI.Agent.Copilot.Workspace.Tests.Integration.Fixtures;
using Umbraco.AI.Core.Contexts.ResourceTypes;
using Umbraco.AI.Core.EditableModels;

using Result = Umbraco.AI.Agent.Conversations.Core.Conversations.AIConversationTransferResult;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Integration;

/// <summary>
/// Membership changes that race each other on SQL Server, where only the conversation or project row lock
/// keeps one from acting on what the other is about to change. A third connection holds the row until both are
/// waiting, so they overlap every time.
/// </summary>
/// <remarks>Needs a SQL Server, like <see cref="SqlServerAttachmentLockTests"/>.</remarks>
[TestFixture]
internal sealed class SqlServerOwnershipLockTests
{
    private const string ConnectionVariable = "UMBRACO_AI_TEST_SQLSERVER";

    private readonly Guid _owner = Guid.NewGuid();
    private readonly Guid _member = Guid.NewGuid();
    private readonly Guid _third = Guid.NewGuid();

    private string _server = null!;
    private string _database = null!;
    private string _connectionString = null!;
    private EFCoreAIConversationRepository _conversations = null!;
    private EFCoreAIConversationShareRepository _shares = null!;
    private EFCoreAIProjectRepository _projects = null!;
    private EFCoreAIProjectShareRepository _projectShares = null!;
    private TransactionScopeProvider _scopes = null!;
    private IInterceptor? _commands;
    private Guid _chat;
    private Guid _project;

    [TearDown]
    public async Task DropDatabase()
    {
        if (_database is null)
        {
            return;
        }

        SqlConnection.ClearAllPools();
        await ExecuteAsync(_server, $"ALTER DATABASE [{_database}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{_database}];");
        _database = null!;
        _commands = null;
    }

    [Test]
    public async Task HandOverAgainstTheNewOwnerLeaving([Values] bool readCommittedSnapshot)
    {
        await ArrangeAsync(readCommittedSnapshot);

        var (transfer, leave) = await OverlapAsync(Transfer(_member), () => _shares.LeaveAsync(_chat, _member));

        Guid owner = await OwnerAsync();
        if (transfer == Result.Transferred)
        {
            owner.ShouldBe(_member);
            leave.ShouldBe(AIConversationLeaveResult.IsOwner);
        }
        else
        {
            owner.ShouldBe(_owner);
            transfer.ShouldBe(Result.NotCollaborator);
            leave.ShouldBe(AIConversationLeaveResult.Left);
        }

        await NoShareForTheOwnerAsync();
    }

    [Test]
    public async Task HandOverAgainstRemovingTheNewOwner([Values] bool readCommittedSnapshot)
    {
        await ArrangeAsync(readCommittedSnapshot);

        var (transfer, removed) = await OverlapAsync(Transfer(_member), () => _shares.RevokeAsync(_chat, _owner, _member));

        removed.ShouldBe(transfer != Result.Transferred);
        (await OwnerAsync()).ShouldBe(removed ? _owner : _member);
        await NoShareForTheOwnerAsync();
    }

    [Test]
    public async Task HandOverAgainstStopSharing([Values] bool readCommittedSnapshot)
    {
        await ArrangeAsync(readCommittedSnapshot);

        var (transfer, removed) = await OverlapAsync(Transfer(_member), () => _shares.RevokeAllAsync(_chat, _owner));

        (removed is not null).ShouldBe(transfer != Result.Transferred);
        (await OwnerAsync()).ShouldBe(removed is null ? _member : _owner);
        await NoShareForTheOwnerAsync();
    }

    [Test]
    public async Task TwoHandOvers([Values] bool readCommittedSnapshot)
    {
        await ArrangeAsync(readCommittedSnapshot);

        var (first, second) = await OverlapAsync(Transfer(_member), Transfer(_third));

        new[] { first, second }.ShouldBe([Result.Transferred, Result.NotOwner], ignoreOrder: true);
        (await OwnerAsync()).ShouldBe(first == Result.Transferred ? _member : _third);
        await NoShareForTheOwnerAsync();
    }

    [Test]
    public async Task HandOverAgainstSharingWithAnotherPerson([Values] bool readCommittedSnapshot)
    {
        await ArrangeAsync(readCommittedSnapshot);
        Guid added = Guid.NewGuid();

        var (transfer, shared) = await OverlapAsync(Transfer(_member), () => _shares.SaveAsync(NewShare(added)));

        // The hand-over is queued for the row first, so the old owner no longer owns the chat when they share.
        transfer.ShouldBe(Result.Transferred);
        shared.ShouldBeNull();
        (await _shares.GetActiveShareAsync(_chat, added)).ShouldBeNull();
    }

    // Each save reads the blob, replaces one sender's part and writes it back.
    [Test]
    public async Task TwoSendersSavingSessionState([Values] bool readCommittedSnapshot)
    {
        await ArrangeAsync(readCommittedSnapshot);

        async Task<bool> Save(Guid sender)
        {
            await _conversations.UpdateSessionStateJsonAsync(_chat, (stored, _) => $"{stored}{sender};");
            return true;
        }

        await OverlapAsync(() => Save(_member), () => Save(_third));

        var stored = await _conversations.GetSessionStateJsonAsync(_chat);
        stored.ShouldNotBeNull().ShouldContain(_member.ToString());
        stored.ShouldContain(_third.ToString());
    }

    // The list works out each row's access in SQL, which the SQLite tests don't prove for this server.
    [Test]
    public async Task TheListSaysWhatEachUserCanDoWithAProjectChat()
    {
        await ArrangeAsync(readCommittedSnapshot: true);
        Guid viewer = Guid.NewGuid();
        await _projectShares.SaveAsync(new AIProjectShare
        {
            ProjectId = _project,
            SharedWithUserKey = viewer,
            SharedByUserKey = _owner,
            ScopeMode = AIConversationShareScopeMode.Live,
        });
        Guid chat = (await _conversations.CreateAsync(new AIConversation { UserKey = _member, ProjectId = _project })).Id;

        async Task<AIConversationAccessLevel> AccessAsync(Guid userKey)
            => (await _conversations.GetPagedAsync(userKey, 0, 10, new AIConversationListQuery { ProjectId = _project })).Items.Single(c => c.Id == chat).Access;

        (await AccessAsync(_member), await AccessAsync(_owner), await AccessAsync(_third), await AccessAsync(viewer))
            .ShouldBe((
                AIConversationAccessLevel.Owner,
                AIConversationAccessLevel.Collaborator,
                AIConversationAccessLevel.Collaborator,
                AIConversationAccessLevel.Viewer));
    }

    [Test]
    public async Task TheSharedProjectsListPagesWhatOthersShareWithTheUser()
    {
        await ArrangeAsync(readCommittedSnapshot: true);
        Guid other = (await _projects.SaveAsync(new AIProject { Name = "Q", UserKey = _third }, _ => { })).Id;
        await _projectShares.SaveAsync(new AIProjectShare
        {
            ProjectId = other,
            SharedWithUserKey = _member,
            SharedByUserKey = _third,
            ScopeMode = AIConversationShareScopeMode.Live,
        });

        var (first, total) = await _projectShares.GetSharedWithUserPagedAsync(_member, 0, 1);
        var (second, _) = await _projectShares.GetSharedWithUserPagedAsync(_member, 1, 1);

        total.ShouldBe(2);
        first.Concat(second).Select(p => p.ProjectId).ShouldBe([other, _project]);
        (await _projectShares.GetSharedWithUserPagedAsync(_owner, 0, 10)).Total.ShouldBe(0);
    }

    // A run stores its messages while the chat is handed over. Both take the chat row first.
    [Test]
    public async Task StoringARunsMessagesAgainstAHandOver([Values] bool readCommittedSnapshot, [Values] bool transferFirst)
    {
        await ArrangeAsync(readCommittedSnapshot);
        Func<Task<bool>> store = async () =>
        {
            await _conversations.AddMessagesAsync(
                _chat,
                [new AIMessage { Role = "user", SenderUserKey = _owner, ContentJson = "{}" }]);
            return true;
        };

        Result transfer = transferFirst
            ? (await OverlapAsync(Transfer(_member), store)).Item1
            : (await OverlapAsync(store, Transfer(_member))).Item2;

        transfer.ShouldBe(Result.Transferred);
        (await OwnerAsync()).ShouldBe(_member);
        (await _conversations.GetMessagesAsync(_chat)).ShouldHaveSingleItem().SenderUserKey.ShouldBe(_owner);
    }

    // Holding the row from the start keeps a hand-over from getting in between the store's read and its writes,
    // which is how the two could deadlock.
    [Test]
    public async Task StoringARunsMessagesHoldsTheChatBeforeItWrites([Values] bool readCommittedSnapshot)
    {
        await ArrangeAsync(readCommittedSnapshot);
        using var hasRead = new ManualResetEventSlim();
        using var mayWrite = new ManualResetEventSlim();
        _commands = new PauseAfterRead("MAX(", hasRead, mayWrite);
        Task store = Task.Run(() => _conversations.AddMessagesAsync(
            _chat, [new AIMessage { Role = "user", SenderUserKey = _owner, ContentJson = "{}" }]));
        hasRead.Wait(TimeSpan.FromSeconds(30)).ShouldBeTrue();

        Task<Result> transfer = Task.Run(Transfer(_member));
        SpinWait.SpinUntil(() => transfer.IsCompleted || BlockedCount() >= 1, TimeSpan.FromSeconds(30)).ShouldBeTrue();
        bool handedOverDuringTheStore = transfer.IsCompleted;
        mayWrite.Set();
        await Task.WhenAll(store, transfer);

        handedOverDuringTheStore.ShouldBeFalse();
    }

    // The leave is queued for the row first, so the save reaches it after the member is gone.
    [Test]
    public async Task AnAttachmentSaveBehindTheMemberLeaving([Values] bool readCommittedSnapshot)
    {
        await ArrangeAsync(readCommittedSnapshot);

        var (leave, saved) = await OverlapAsync(
            () => _shares.LeaveAsync(_chat, _member),
            () => _conversations.UpdateAttachmentsAsync(_chat, _member, (stored, _) => stored.ContextIds = [Guid.NewGuid()]));

        leave.ShouldBe(AIConversationLeaveResult.Left);
        saved.ShouldBeNull();
        (await _conversations.GetByIdAsync(_chat))!.ContextIds.ShouldBeEmpty();
    }

    [Test]
    public async Task AMemberLeavingWaitsForTheirAttachmentSaveInFlight([Values] bool readCommittedSnapshot)
    {
        await ArrangeAsync(readCommittedSnapshot);
        using var hasRead = new ManualResetEventSlim();
        using var mayWrite = new ManualResetEventSlim();
        Task<AIConversation?> save = Task.Run(() => _conversations.UpdateAttachmentsAsync(_chat, _member, (_, _) =>
        {
            hasRead.Set();
            mayWrite.Wait(TimeSpan.FromSeconds(30));
        }));
        hasRead.Wait(TimeSpan.FromSeconds(30)).ShouldBeTrue();

        Task<AIConversationLeaveResult> leave = Task.Run(() => _shares.LeaveAsync(_chat, _member));
        SpinWait.SpinUntil(() => leave.IsCompleted || BlockedCount() >= 1, TimeSpan.FromSeconds(30)).ShouldBeTrue();
        bool leftDuringTheSave = leave.IsCompleted;
        mayWrite.Set();
        await Task.WhenAll(save, leave);

        leftDuringTheSave.ShouldBeFalse();
    }

    // --- Projects ---

    [Test]
    public async Task ProjectHandOverAgainstTheNewOwnerLeaving([Values] bool readCommittedSnapshot)
    {
        await ArrangeAsync(readCommittedSnapshot);

        var (transfer, leave) = await OverlapOnProjectAsync(
            TransferProject(_member), () => _projectShares.LeaveAsync(_project, _member));

        transfer.ShouldBe(Result.Transferred);
        leave.ShouldBe(AIConversationLeaveResult.IsOwner);
        (await ProjectOwnerAsync()).ShouldBe(_member);
        await NoShareForTheProjectOwnerAsync();
    }

    [Test]
    public async Task ProjectLeaveAheadOfAHandOverToTheLeaver([Values] bool readCommittedSnapshot)
    {
        await ArrangeAsync(readCommittedSnapshot);

        var (leave, transfer) = await OverlapOnProjectAsync(
            () => _projectShares.LeaveAsync(_project, _member), TransferProject(_member));

        leave.ShouldBe(AIConversationLeaveResult.Left);
        transfer.ShouldBe(Result.NotCollaborator);
        (await ProjectOwnerAsync()).ShouldBe(_owner);
    }

    [Test]
    public async Task ProjectHandOverAgainstRemovingTheNewOwner([Values] bool readCommittedSnapshot)
    {
        await ArrangeAsync(readCommittedSnapshot);

        var (transfer, removed) = await OverlapOnProjectAsync(
            TransferProject(_member), () => _projectShares.RevokeAsync(_project, _owner, _member));

        transfer.ShouldBe(Result.Transferred);
        removed.ShouldBeFalse();
        (await ProjectOwnerAsync()).ShouldBe(_member);
        await NoShareForTheProjectOwnerAsync();
    }

    [Test]
    public async Task ProjectHandOverAgainstStopSharing([Values] bool readCommittedSnapshot)
    {
        await ArrangeAsync(readCommittedSnapshot);

        var (transfer, removed) = await OverlapOnProjectAsync(
            TransferProject(_member), () => _projectShares.RevokeAllAsync(_project, _owner));

        transfer.ShouldBe(Result.Transferred);
        removed.ShouldBeNull();
        (await ProjectOwnerAsync()).ShouldBe(_member);
        await NoShareForTheProjectOwnerAsync();
    }

    [Test]
    public async Task TwoProjectHandOvers([Values] bool readCommittedSnapshot)
    {
        await ArrangeAsync(readCommittedSnapshot);

        var (first, second) = await OverlapOnProjectAsync(TransferProject(_member), TransferProject(_third));

        first.ShouldBe(Result.Transferred);
        second.ShouldBe(Result.NotOwner);
        (await ProjectOwnerAsync()).ShouldBe(_member);
        await NoShareForTheProjectOwnerAsync();
    }

    [Test]
    public async Task ProjectHandOverAgainstSharingWithAnotherPerson([Values] bool readCommittedSnapshot)
    {
        await ArrangeAsync(readCommittedSnapshot);
        Guid added = Guid.NewGuid();

        var (transfer, shared) = await OverlapOnProjectAsync(
            TransferProject(_member), () => _projectShares.SaveAsync(NewProjectShare(added)));

        transfer.ShouldBe(Result.Transferred);
        shared.ShouldBeNull();
        (await _projectShares.GetActiveShareAsync(_project, added)).ShouldBeNull();
    }

    [Test]
    public async Task ProjectHandOverAgainstADeleteByTheOldOwner([Values] bool readCommittedSnapshot)
    {
        await ArrangeAsync(readCommittedSnapshot);

        var (transfer, delete) = await OverlapOnProjectAsync(
            TransferProject(_member), () => _projects.DeleteAsync(_project, _owner));

        transfer.ShouldBe(Result.Transferred);
        delete.ShouldBe(AIProjectDeleteResult.NotOwner);
        (await ProjectOwnerAsync()).ShouldBe(_member);
    }

    [Test]
    public async Task ADeleteAheadOfAProjectHandOver([Values] bool readCommittedSnapshot)
    {
        await ArrangeAsync(readCommittedSnapshot);

        var (delete, transfer) = await OverlapOnProjectAsync(
            () => _projects.DeleteAsync(_project, _owner), TransferProject(_member));

        delete.ShouldBe(AIProjectDeleteResult.Deleted);
        transfer.ShouldBe(Result.NotOwner);
    }

    // The update's ownership check is the one the project service runs inside the write.
    [Test]
    public async Task ProjectHandOverAgainstAnInstructionsSaveByTheOldOwner([Values] bool readCommittedSnapshot)
    {
        await ArrangeAsync(readCommittedSnapshot);

        var (transfer, saved) = await OverlapOnProjectAsync(
            TransferProject(_member),
            async () =>
            {
                var update = new AIProject { Id = _project, Name = "P", UserKey = _owner, Instructions = "Mine" };
                return await Record(() => _projects.SaveAsync(
                    update,
                    stored =>
                    {
                        if (stored?.UserKey != _owner)
                        {
                            throw new InvalidOperationException("not the owner");
                        }
                    }));
            });

        transfer.ShouldBe(Result.Transferred);
        saved.ShouldBeOfType<InvalidOperationException>();
        (await _projects.GetByIdAsync(_project))!.Instructions.ShouldBeNull();
    }

    [Test]
    public async Task AProjectAttachmentSaveBehindTheMemberLeaving([Values] bool readCommittedSnapshot)
    {
        await ArrangeAsync(readCommittedSnapshot);

        var (leave, saved) = await OverlapOnProjectAsync(
            () => _projectShares.LeaveAsync(_project, _member),
            () => _projects.UpdateAttachmentsAsync(_project, _member, stored => stored.ContextIds = [Guid.NewGuid()]));

        leave.ShouldBe(AIConversationLeaveResult.Left);
        saved.ShouldBeNull();
        (await _projects.GetByIdAsync(_project))!.ContextIds.ShouldBeEmpty();
    }

    [Test]
    public async Task ANewChatBehindTheMemberLeaving([Values] bool readCommittedSnapshot)
    {
        await ArrangeAsync(readCommittedSnapshot);

        var (leave, error) = await OverlapOnProjectAsync(
            () => _projectShares.LeaveAsync(_project, _member),
            () => Record(() => _conversations.CreateAsync(new AIConversation { UserKey = _member, ProjectId = _project })));

        leave.ShouldBe(AIConversationLeaveResult.Left);
        error.ShouldBeOfType<AIProjectUnavailableException>();
    }

    // The delete must see a chat that is written but not committed yet, not set its project to nothing.
    [TestCase(true, true)]
    [TestCase(true, false)]
    [TestCase(false, true)]
    [TestCase(false, false)]
    public async Task ADeleteWaitsForAChatBeingPutIntoTheProject(bool readCommittedSnapshot, bool moved)
    {
        await ArrangeAsync(readCommittedSnapshot);
        Guid chat = moved ? (await _conversations.CreateAsync(new AIConversation { UserKey = _member })).Id : Guid.NewGuid();

        var (_, delete) = await DeleteDuringAsync(moved
            ? () => _conversations.UpdateAsync(
                new AIConversation { Id = chat, UserKey = _member, ProjectId = _project }, _member, _ => { })
            : () => _conversations.CreateAsync(new AIConversation { Id = chat, UserKey = _member, ProjectId = _project }));

        delete.ShouldBe(AIProjectDeleteResult.InUse);
        (await _conversations.GetByIdAsync(chat))!.ProjectId.ShouldBe(_project);
    }

    // The attachment save holds the chat row and then wants the project row; the delete holds the project row.
    [Test]
    public async Task ADeleteDuringAMembersChatAttachmentSaveIsRefusedWithoutADeadlock([Values] bool readCommittedSnapshot)
    {
        await ArrangeAsync(readCommittedSnapshot);
        Guid chat = (await _conversations.CreateAsync(new AIConversation { UserKey = _owner, ProjectId = _project })).Id;

        // The delete queues for the project row first, so it gets it while the save still holds the chat row.
        var (delete, saved) = await OverlapOnProjectAsync(
            () => _projects.DeleteAsync(_project, _owner),
            () => _conversations.UpdateAttachmentsAsync(chat, _member, (stored, _) => stored.ContextIds = [Guid.NewGuid()]));

        delete.ShouldBe(AIProjectDeleteResult.InUse);
        saved.ShouldNotBeNull();
    }

    // --- A chat whose starter leaves or comes back while the project's owner changes it ---
    // The member started the chat. Each change is decided by where they are when it gets the project row.

    [Test]
    public async Task ADeleteByTheProjectOwnerBehindTheStarterLeaving([Values] bool readCommittedSnapshot)
    {
        Guid chat = await ArrangeStartersChatAsync(readCommittedSnapshot);

        var (_, deleted) = await OverlapOnProjectAsync(
            () => _projectShares.LeaveAsync(_project, _member), () => _conversations.DeleteAsync(chat, _owner));

        deleted.ShouldBeTrue();
    }

    [Test]
    public async Task ADeleteByTheProjectOwnerAheadOfTheStarterLeaving([Values] bool readCommittedSnapshot)
    {
        Guid chat = await ArrangeStartersChatAsync(readCommittedSnapshot);

        var (deleted, leave) = await OverlapOnProjectAsync(
            () => _conversations.DeleteAsync(chat, _owner), () => _projectShares.LeaveAsync(_project, _member));

        deleted.ShouldBeFalse();
        leave.ShouldBe(AIConversationLeaveResult.Left);
        (await _conversations.GetByIdAsync(chat)).ShouldNotBeNull();
    }

    [Test]
    public async Task ADeleteByTheProjectOwnerBehindTheStarterBeingAddedBack([Values] bool readCommittedSnapshot)
    {
        Guid chat = await ArrangeStartersChatAsync(readCommittedSnapshot);
        await _projectShares.LeaveAsync(_project, _member);

        var (_, deleted) = await OverlapOnProjectAsync(
            () => _projectShares.SaveAsync(NewProjectShare(_member)), () => _conversations.DeleteAsync(chat, _owner));

        deleted.ShouldBeFalse();
        (await _conversations.GetByIdAsync(chat)).ShouldNotBeNull();
    }

    [Test]
    public async Task ARenameByTheProjectOwnerBehindTheStarterBeingAddedBack([Values] bool readCommittedSnapshot)
    {
        Guid chat = await ArrangeStartersChatAsync(readCommittedSnapshot);
        await _projectShares.LeaveAsync(_project, _member);

        var (_, error) = await OverlapOnProjectAsync(
            () => _projectShares.SaveAsync(NewProjectShare(_member)),
            () => Record(() => _conversations.UpdateAsync(
                new AIConversation { Id = chat, UserKey = _member, ProjectId = _project, Title = "Renamed" },
                _owner,
                _ => { })));

        error.ShouldBeOfType<InvalidOperationException>();
        (await _conversations.GetByIdAsync(chat))!.Title.ShouldBeNull();
    }

    [Test]
    public async Task ATruncateAfterAnApprovalAnswer_CutsAfterTheQuestion()
    {
        Guid chat = await ArrangeStartersChatAsync(readCommittedSnapshot: true);
        var request = new ToolApprovalRequestContent("ficc_c", new FunctionCallContent("c", "delete_content"));
        var answer = new ChatMessage(ChatRole.User, [request.CreateResponse(true)]);
        await _conversations.AddMessagesAsync(
            chat,
            [new AIMessage { Role = "user", SenderUserKey = _owner, ContentJson = AIStoredMessageMapper.Serialize(answer) }]);

        (await _conversations.GetLastUserMessageSenderAsync(chat)).ShouldBe(_member);
        (await _conversations.DeleteMessagesAfterLastUserMessageAsync(chat, _member)).ShouldBe(2);
    }

    [Test]
    public async Task ATruncateByTheStarterBehindBeingRemoved([Values] bool readCommittedSnapshot)
    {
        Guid chat = await ArrangeStartersChatAsync(readCommittedSnapshot);

        var (_, error) = await OverlapOnProjectAsync(
            () => _projectShares.RevokeAsync(_project, _owner, _member),
            () => Record(() => _conversations.DeleteMessagesAfterLastUserMessageAsync(chat, _member)));

        error.ShouldBeOfType<InvalidOperationException>();
        (await _conversations.GetMessagesAsync(chat)).Count.ShouldBe(2);
    }

    [Test]
    public async Task AChatShareByTheProjectOwnerBehindTheStarterBeingAddedBack([Values] bool readCommittedSnapshot)
    {
        Guid chat = await ArrangeStartersChatAsync(readCommittedSnapshot);
        await _projectShares.LeaveAsync(_project, _member);
        var share = NewShare(Guid.NewGuid());
        share.ConversationId = chat;

        var (_, saved) = await OverlapOnProjectAsync(
            () => _projectShares.SaveAsync(NewProjectShare(_member)), () => _shares.SaveAsync(share));

        saved.ShouldBeNull();
        (await _shares.GetActiveByConversationAsync(chat)).ShouldBeEmpty();
    }

    // Both take the chat row, then the project row.
    [Test]
    public async Task ADeleteOfTheStartersChatBehindADeleteOfTheProject([Values] bool readCommittedSnapshot)
    {
        Guid chat = await ArrangeStartersChatAsync(readCommittedSnapshot);
        await _projectShares.LeaveAsync(_project, _member);

        var (project, deleted) = await OverlapOnProjectAsync(
            () => _projects.DeleteAsync(_project, _owner), () => _conversations.DeleteAsync(chat, _owner));

        project.ShouldBe(AIProjectDeleteResult.InUse);
        deleted.ShouldBeTrue();
    }

    // A move holds the project it leaves as well as the one it joins, so two moves in opposite directions
    // take them in the same order.
    [Test]
    public async Task TwoChatsSwappingProjectsDoNotDeadlock([Values] bool readCommittedSnapshot)
    {
        Guid first = await ArrangeStartersChatAsync(readCommittedSnapshot);
        Guid other = (await _projects.SaveAsync(new AIProject { Name = "Q", UserKey = _member }, _ => { })).Id;
        Guid second = (await _conversations.CreateAsync(new AIConversation { UserKey = _member, ProjectId = other })).Id;
        Func<Task<bool>> Move(Guid chat, Guid to) => async () =>
        {
            await _conversations.UpdateAsync(
                new AIConversation { Id = chat, UserKey = _member, ProjectId = to }, _member, _ => { });
            return true;
        };

        await OverlapOnProjectAsync(Move(first, other), Move(second, _project));

        (await _conversations.GetByIdAsync(first))!.ProjectId.ShouldBe(other);
        (await _conversations.GetByIdAsync(second))!.ProjectId.ShouldBe(_project);
    }

    private async Task<Guid> ArrangeStartersChatAsync(bool readCommittedSnapshot)
    {
        await ArrangeAsync(readCommittedSnapshot);
        Guid chat = (await _conversations.CreateAsync(new AIConversation { UserKey = _member, ProjectId = _project })).Id;
        await _conversations.AddMessagesAsync(
            chat,
            [
                new AIMessage { Role = "user", SenderUserKey = _member, ContentJson = "{}" },
                new AIMessage { Role = "assistant", ContentJson = "[]" },
            ]);
        return chat;
    }

    // Holds the write open just before its commit, then deletes the project.
    private async Task<(bool, AIProjectDeleteResult)> DeleteDuringAsync(Func<Task> write)
    {
        using var written = new ManualResetEventSlim();
        using var mayCommit = new ManualResetEventSlim();
        _scopes.BeforeCommit = () =>
        {
            _scopes.BeforeCommit = null;
            written.Set();
            mayCommit.Wait(TimeSpan.FromSeconds(30));
        };
        Task writing = Task.Run(write);
        written.Wait(TimeSpan.FromSeconds(30)).ShouldBeTrue();

        Task<AIProjectDeleteResult> delete = Task.Run(() => _projects.DeleteAsync(_project, _owner));
        SpinWait.SpinUntil(() => delete.IsCompleted || BlockedCount() >= 1, TimeSpan.FromSeconds(30)).ShouldBeTrue();
        mayCommit.Set();
        await writing;
        return (true, await delete);
    }

    private static async Task<Exception?> Record(Func<Task> action)
    {
        try
        {
            await action();
            return null;
        }
        catch (Exception exception)
        {
            return exception;
        }
    }

    private Func<Task<Result>> TransferProject(Guid to)
        => () => _projectShares.TransferOwnerAsync(_project, _owner, to, leave: false);

    private async Task<Guid> ProjectOwnerAsync() => (await _projects.GetByIdAsync(_project))!.UserKey;

    private async Task NoShareForTheProjectOwnerAsync()
        => (await _projectShares.GetActiveShareAsync(_project, await ProjectOwnerAsync())).ShouldBeNull();

    private Func<Task<Result>> Transfer(Guid to) => () => _shares.TransferOwnerAsync(_chat, _owner, to, leave: false);

    private Task<(TFirst, TSecond)> OverlapAsync<TFirst, TSecond>(Func<Task<TFirst>> first, Func<Task<TSecond>> second)
        => OverlapAsync("umbracoAIConversationsConversation", _chat, first, second);

    private Task<(TFirst, TSecond)> OverlapOnProjectAsync<TFirst, TSecond>(Func<Task<TFirst>> first, Func<Task<TSecond>> second)
        => OverlapAsync("umbracoAIConversationsProject", _project, first, second);

    private async Task<(TFirst, TSecond)> OverlapAsync<TFirst, TSecond>(
        string table,
        Guid id,
        Func<Task<TFirst>> first,
        Func<Task<TSecond>> second)
    {
        await using var blocker = new SqlConnection(_connectionString);
        await blocker.OpenAsync();
        await using SqlTransaction hold = blocker.BeginTransaction();
        await using (var command = new SqlCommand(
            $"UPDATE {table} SET Version = Version WHERE Id = @id", blocker, hold))
        {
            command.Parameters.AddWithValue("@id", id);
            await command.ExecuteNonQueryAsync();
        }

        Task<TFirst> firstTask = Task.Run(first);
        SpinWait.SpinUntil(() => firstTask.IsCompleted || BlockedCount() >= 1, TimeSpan.FromSeconds(30)).ShouldBeTrue();
        Task<TSecond> secondTask = Task.Run(second);
        SpinWait.SpinUntil(() => secondTask.IsCompleted || BlockedCount() >= 2, TimeSpan.FromSeconds(30)).ShouldBeTrue();

        await hold.CommitAsync();
        return (await firstTask, await secondTask);
    }

    private async Task ArrangeAsync(bool readCommittedSnapshot)
    {
        string? server = Environment.GetEnvironmentVariable(ConnectionVariable);
        if (string.IsNullOrWhiteSpace(server))
        {
            Assert.Ignore($"Set {ConnectionVariable} to run the SQL Server lock tests.");
        }

        _server = server!;
        _database = $"uai_owner_{Guid.NewGuid():N}";
        await ExecuteAsync(
            _server,
            $"CREATE DATABASE [{_database}]; ALTER DATABASE [{_database}] SET READ_COMMITTED_SNAPSHOT {(readCommittedSnapshot ? "ON" : "OFF")};");
        _connectionString = new SqlConnectionStringBuilder(_server) { InitialCatalog = _database }.ToString();

        await using (UmbracoAIConversationsDbContext context = CreateContext())
        {
            await context.Database.MigrateAsync();
        }

        _scopes = new TransactionScopeProvider(CreateContext, connection => connection.BeginTransaction());
        var serializer = Mock.Of<IAIEditableModelSerializer>();
        var resourceTypes = new AIContextResourceTypeCollection(() => []);
        _conversations = new EFCoreAIConversationRepository(_scopes, new AIConversationEntityFactory(serializer, resourceTypes));
        _shares = new EFCoreAIConversationShareRepository(_scopes);
        _projects = new EFCoreAIProjectRepository(_scopes, new AIProjectFactory(serializer, resourceTypes));
        _projectShares = new EFCoreAIProjectShareRepository(_scopes);
        _chat = (await _conversations.CreateAsync(new AIConversation { UserKey = _owner })).Id;
        await _shares.SaveAsync(NewShare(_member));
        await _shares.SaveAsync(NewShare(_third));
        _project = (await _projects.SaveAsync(new AIProject { Name = "P", UserKey = _owner }, _ => { })).Id;
        await _projectShares.SaveAsync(NewProjectShare(_member));
        await _projectShares.SaveAsync(NewProjectShare(_third));
    }

    private AIProjectShare NewProjectShare(Guid recipient) => new()
    {
        ProjectId = _project,
        SharedWithUserKey = recipient,
        SharedByUserKey = _owner,
        ScopeMode = AIConversationShareScopeMode.Collaborative,
    };

    private AIConversationShare NewShare(Guid recipient) => new()
    {
        ConversationId = _chat,
        SharedWithUserKey = recipient,
        SharedByUserKey = _owner,
        ScopeMode = AIConversationShareScopeMode.Collaborative,
    };

    private async Task<Guid> OwnerAsync() => (await _conversations.GetByIdAsync(_chat))!.UserKey;

    private async Task NoShareForTheOwnerAsync()
        => (await _shares.GetActiveShareAsync(_chat, await OwnerAsync())).ShouldBeNull();

    private int BlockedCount()
    {
        using var connection = new SqlConnection(_server);
        connection.Open();
        using var command = new SqlCommand(
            "SELECT COUNT(*) FROM sys.dm_exec_requests WHERE blocking_session_id <> 0 AND database_id = DB_ID(@database)",
            connection);
        command.Parameters.AddWithValue("@database", _database);
        return (int)command.ExecuteScalar();
    }

    private UmbracoAIConversationsDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<UmbracoAIConversationsDbContext>();
        UmbracoAIConversationsDbContext.ConfigureProvider(options, _connectionString, "Microsoft.Data.SqlClient");
        if (_commands is not null)
        {
            options.AddInterceptors(_commands);
        }

        return new UmbracoAIConversationsDbContext(options.Options);
    }

    private static async Task ExecuteAsync(string connectionString, string sql)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new SqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    // Holds the first query whose SQL contains the given text, once it has run.
    private sealed class PauseAfterRead(string sql, ManualResetEventSlim hasRead, ManualResetEventSlim mayGoOn)
        : DbCommandInterceptor
    {
        public override ValueTask<DbDataReader> ReaderExecutedAsync(
            DbCommand command,
            CommandExecutedEventData eventData,
            DbDataReader result,
            CancellationToken cancellationToken = default)
        {
            if (!hasRead.IsSet && command.CommandText.Contains(sql))
            {
                hasRead.Set();
                mayGoOn.Wait(TimeSpan.FromSeconds(30), cancellationToken);
            }

            return ValueTask.FromResult(result);
        }
    }
}
