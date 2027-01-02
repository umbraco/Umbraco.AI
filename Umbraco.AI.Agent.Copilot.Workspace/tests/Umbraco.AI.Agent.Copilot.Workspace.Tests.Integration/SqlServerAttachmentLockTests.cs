using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

using Moq;

using NUnit.Framework;

using Shouldly;

using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Conversations.Core.Projects;
using Umbraco.AI.Agent.Conversations.Persistence;
using Umbraco.AI.Agent.Conversations.Persistence.Conversations;
using Umbraco.AI.Agent.Conversations.Persistence.Projects;
using Umbraco.AI.Agent.Copilot.Workspace.Tests.Integration.Fixtures;
using Umbraco.AI.Core.Contexts.ResourceTypes;
using Umbraco.AI.Core.EditableModels;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Integration;

/// <summary>
/// Two overlapping attachment saves on SQL Server, where nothing but the repository's own row lock stops the
/// second from landing between the first one's read and its write.
/// </summary>
/// <remarks>
/// Needs a SQL Server, so it is skipped unless <c>UMBRACO_AI_TEST_SQLSERVER</c> holds a connection string
/// for a login that can create databases. Each case creates a database and drops it again.
/// </remarks>
[TestFixture]
internal sealed class SqlServerAttachmentLockTests
{
    private const string ConnectionVariable = "UMBRACO_AI_TEST_SQLSERVER";

    private string _server = null!;
    private string _database = null!;
    private string _connectionString = null!;

    public enum Save
    {
        ConversationUpdate,
        ConversationAttachments,
        ProjectSave,
        ProjectAttachments,
    }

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

    // Given a save that has read the stored attachments, when another adds to them, then both additions stay
    [Test]
    public async Task OverlappingSaves_KeepBothAdditions(
        [Values] Save save,
        [Values] bool readCommittedSnapshot)
    {
        await CreateDatabaseAsync(readCommittedSnapshot);
        var scopes = new TransactionScopeProvider(CreateContext, connection => connection.BeginTransaction());
        var serializer = Mock.Of<IAIEditableModelSerializer>();
        var resourceTypes = new AIContextResourceTypeCollection(() => []);
        var conversations = new EFCoreAIConversationRepository(scopes, new AIConversationEntityFactory(serializer, resourceTypes));
        var projects = new EFCoreAIProjectRepository(scopes, new AIProjectFactory(serializer, resourceTypes));

        Guid owner = Guid.NewGuid();
        Guid id = save is Save.ProjectSave or Save.ProjectAttachments
            ? (await projects.SaveAsync(new AIProject { Name = "P", UserKey = owner }, _ => { })).Id
            : (await conversations.CreateAsync(new AIConversation { UserKey = owner })).Id;

        // Adds one context to whatever the write sees as stored.
        Task Add(Guid contextId, Action afterRead) => Task.Run(async () =>
        {
            switch (save)
            {
                case Save.ConversationUpdate:
                    var conversation = new AIConversation { Id = id, UserKey = owner };
                    await conversations.UpdateAsync(conversation, owner, stored =>
                    {
                        conversation.ContextIds = [.. stored.ContextIds, contextId];
                        afterRead();
                    });
                    break;
                case Save.ConversationAttachments:
                    await conversations.UpdateAttachmentsAsync(id, owner, (stored, _) =>
                    {
                        stored.ContextIds = [.. stored.ContextIds, contextId];
                        afterRead();
                    });
                    break;
                case Save.ProjectSave:
                    var project = new AIProject { Id = id, Name = "P", UserKey = owner };
                    await projects.SaveAsync(project, stored =>
                    {
                        project.ContextIds = [.. stored!.ContextIds, contextId];
                        afterRead();
                    });
                    break;
                default:
                    await projects.UpdateAttachmentsAsync(id, owner, stored =>
                    {
                        stored.ContextIds = [.. stored.ContextIds, contextId];
                        afterRead();
                    });
                    break;
            }
        });

        Guid first = Guid.NewGuid(), second = Guid.NewGuid();
        using var hasRead = new ManualResetEventSlim();
        using var mayWrite = new ManualResetEventSlim();

        Task firstSave = Add(first, () =>
        {
            hasRead.Set();
            mayWrite.Wait(TimeSpan.FromSeconds(30));
        });
        hasRead.Wait(TimeSpan.FromSeconds(30)).ShouldBeTrue();

        // Without the lock the second save commits here; with it, it waits for the first.
        Task secondSave = Add(second, () => { });
        SpinWait.SpinUntil(() => secondSave.IsCompleted || IsAnySaveBlocked(), TimeSpan.FromSeconds(30)).ShouldBeTrue();
        mayWrite.Set();
        await Task.WhenAll(firstSave, secondSave);

        IList<Guid> contextIds = save is Save.ProjectSave or Save.ProjectAttachments
            ? (await projects.GetByIdAsync(id))!.ContextIds
            : (await conversations.GetByIdAsync(id))!.ContextIds;
        contextIds.ShouldBe([first, second]);
    }

    private async Task CreateDatabaseAsync(bool readCommittedSnapshot)
    {
        string? server = Environment.GetEnvironmentVariable(ConnectionVariable);
        if (string.IsNullOrWhiteSpace(server))
        {
            Assert.Ignore($"Set {ConnectionVariable} to run the SQL Server lock tests.");
        }

        _server = server!;
        _database = $"uai_lock_{Guid.NewGuid():N}";
        await ExecuteAsync(
            _server,
            $"CREATE DATABASE [{_database}]; ALTER DATABASE [{_database}] SET READ_COMMITTED_SNAPSHOT {(readCommittedSnapshot ? "ON" : "OFF")};");
        _connectionString = new SqlConnectionStringBuilder(_server) { InitialCatalog = _database }.ToString();

        await using UmbracoAIConversationsDbContext context = CreateContext();
        await context.Database.MigrateAsync();
    }

    private bool IsAnySaveBlocked()
    {
        using var connection = new SqlConnection(_server);
        connection.Open();
        using var command = new SqlCommand(
            "SELECT COUNT(*) FROM sys.dm_exec_requests WHERE blocking_session_id <> 0 AND database_id = DB_ID(@database)",
            connection);
        command.Parameters.AddWithValue("@database", _database);
        return (int)command.ExecuteScalar() > 0;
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
