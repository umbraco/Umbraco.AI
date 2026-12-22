using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

using Moq;

using NUnit.Framework;

using Shouldly;

using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Conversations.Persistence;
using Umbraco.AI.Agent.Conversations.Persistence.Conversations;
using Umbraco.AI.Agent.Copilot.Workspace.Tests.Integration.Fixtures;
using Umbraco.AI.Core.Contexts.ResourceTypes;
using Umbraco.AI.Core.EditableModels;

using Result = Umbraco.AI.Agent.Conversations.Core.Conversations.AIConversationTransferResult;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Integration;

/// <summary>
/// Membership changes that race each other on SQL Server, where only the conversation row lock keeps one from
/// acting on what the other is about to change. A third connection holds the row until both are waiting, so
/// they overlap every time.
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
    private Guid _chat;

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

    // The leave is queued for the row first, so the save reaches it after the member is gone.
    [Test]
    public async Task AnAttachmentSaveBehindTheMemberLeaving([Values] bool readCommittedSnapshot)
    {
        await ArrangeAsync(readCommittedSnapshot);

        var (leave, saved) = await OverlapAsync(
            () => _shares.LeaveAsync(_chat, _member),
            () => _conversations.UpdateAttachmentsAsync(_chat, _member, stored => stored.ContextIds = [Guid.NewGuid()]));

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
        Task<AIConversation?> save = Task.Run(() => _conversations.UpdateAttachmentsAsync(_chat, _member, _ =>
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

    private Func<Task<Result>> Transfer(Guid to) => () => _shares.TransferOwnerAsync(_chat, _owner, to, leave: false);

    private async Task<(TFirst, TSecond)> OverlapAsync<TFirst, TSecond>(Func<Task<TFirst>> first, Func<Task<TSecond>> second)
    {
        await using var blocker = new SqlConnection(_connectionString);
        await blocker.OpenAsync();
        await using SqlTransaction hold = blocker.BeginTransaction();
        await using (var command = new SqlCommand(
            "UPDATE umbracoAIConversationsConversation SET Version = Version WHERE Id = @id", blocker, hold))
        {
            command.Parameters.AddWithValue("@id", _chat);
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

        var scopes = new TransactionScopeProvider(CreateContext, connection => connection.BeginTransaction());
        _conversations = new EFCoreAIConversationRepository(scopes, new AIConversationEntityFactory(
            Mock.Of<IAIEditableModelSerializer>(), new AIContextResourceTypeCollection(() => [])));
        _shares = new EFCoreAIConversationShareRepository(scopes);
        _chat = (await _conversations.CreateAsync(new AIConversation { UserKey = _owner })).Id;
        await _shares.SaveAsync(NewShare(_member));
        await _shares.SaveAsync(NewShare(_third));
    }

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
        return new UmbracoAIConversationsDbContext(options.Options);
    }

    private static async Task ExecuteAsync(string connectionString, string sql)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new SqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }
}
