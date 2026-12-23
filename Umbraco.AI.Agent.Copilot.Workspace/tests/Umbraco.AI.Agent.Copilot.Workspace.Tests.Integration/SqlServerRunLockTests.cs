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

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Integration;

/// <summary>
/// Two sends that arrive together on SQL Server. A third connection holds the conversation row until both are
/// waiting on it, so they overlap every time.
/// </summary>
/// <remarks>Needs a SQL Server, like <see cref="SqlServerAttachmentLockTests"/>.</remarks>
[TestFixture]
internal sealed class SqlServerRunLockTests
{
    private const string ConnectionVariable = "UMBRACO_AI_TEST_SQLSERVER";

    private readonly ManualTimeProvider _clock = new();

    private string _server = null!;
    private string _database = null!;
    private string _connectionString = null!;
    private AIConversationRunLock _lock = null!;
    private EFCoreAIConversationRepository _conversations = null!;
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
    public async Task OnlyOneOfTwoTakesWins([Values] bool readCommittedSnapshot, [Values] bool overAStaleLock)
    {
        await ArrangeAsync(readCommittedSnapshot);
        if (overAStaleLock)
        {
            await _lock.TryTakeAsync(_chat, Guid.NewGuid());
            _clock.Advance(AIConversationRunLockResult.StaleAfter);
        }

        Guid first = Guid.NewGuid();
        Guid second = Guid.NewGuid();
        var (a, b) = await OverlapAsync(
            () => _lock.TryTakeAsync(_chat, first),
            () => _lock.TryTakeAsync(_chat, second));

        new[] { a, b }.Count(r => r.LockId is not null).ShouldBe(1);
        (a.LockId is null ? a : b).HolderUserKey.ShouldBe(a.LockId is null ? second : first);
    }

    // The run's two other questions, to see that SQL Server takes them.
    [Test]
    public async Task ARunsAccessAndLastSenderReadsTranslate()
    {
        await ArrangeAsync(readCommittedSnapshot: true);
        var sender = Guid.NewGuid();
        await _conversations.AddMessagesAsync(
            _chat, [new AIMessage { Id = Guid.NewGuid(), Role = "user", ContentJson = "{}", SenderUserKey = sender }]);

        (await _conversations.GetLastUserMessageSenderAsync(_chat)).ShouldBe(sender);
        (await _conversations.GetAccessFactsAsync(_chat, sender))
            .ShouldNotBeNull().IsCollaborator.ShouldBeFalse();
        (await _conversations.GetAccessFactsAsync(Guid.NewGuid(), sender)).ShouldBeNull();
    }

    private async Task<(TResult, TResult)> OverlapAsync<TResult>(Func<Task<TResult>> first, Func<Task<TResult>> second)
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

        Task<TResult> firstTask = Task.Run(first);
        SpinWait.SpinUntil(() => firstTask.IsCompleted || BlockedCount() >= 1, TimeSpan.FromSeconds(30)).ShouldBeTrue();
        Task<TResult> secondTask = Task.Run(second);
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
        _database = $"uai_runlock_{Guid.NewGuid():N}";
        await ExecuteAsync(
            _server,
            $"CREATE DATABASE [{_database}]; ALTER DATABASE [{_database}] SET READ_COMMITTED_SNAPSHOT {(readCommittedSnapshot ? "ON" : "OFF")};");
        _connectionString = new SqlConnectionStringBuilder(_server) { InitialCatalog = _database }.ToString();

        await using (UmbracoAIConversationsDbContext context = CreateContext())
        {
            await context.Database.MigrateAsync();
        }

        var scopes = new TransactionScopeProvider(CreateContext, connection => connection.BeginTransaction());
        _conversations = new EFCoreAIConversationRepository(
            scopes,
            new AIConversationEntityFactory(
                Mock.Of<IAIEditableModelSerializer>(), new AIContextResourceTypeCollection(() => [])));
        _lock = new AIConversationRunLock(scopes, _clock);
        _chat = (await _conversations.CreateAsync(new AIConversation { UserKey = Guid.NewGuid() })).Id;
    }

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
