using Microsoft.Data.SqlClient;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

using Moq;

using NUnit.Framework;

using Shouldly;

using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Conversations.Persistence;
using Umbraco.AI.Agent.Conversations.Persistence.Conversations;
using Umbraco.AI.Agent.Conversations.Persistence.Projects;
using Umbraco.AI.Agent.Copilot.Workspace.Tests.Integration.Fixtures;
using Umbraco.AI.Core.Contexts.ResourceTypes;
using Umbraco.AI.Core.EditableModels;
using Umbraco.AI.Core.UserData;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Notifications;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Integration;

/// <summary>
/// Feature: each person's own pins and archives are stored beside the chat, against the real migrations on
/// both providers.
/// </summary>
/// <remarks>The SQL Server run is opt-in, like <see cref="SqlServerAttachmentLockTests"/>.</remarks>
[TestFixture("Sqlite")]
[TestFixture("SqlServer")]
internal sealed class PersonalPinAndArchiveStorageTests(string provider)
{
    private const string ConnectionVariable = "UMBRACO_AI_TEST_SQLSERVER";
    private static readonly DateTime Start = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    private readonly Guid _user = Guid.NewGuid();
    private readonly Guid _other = Guid.NewGuid();

    private string? _server;
    private string? _database;
    private string _connectionString = null!;
    private string _providerName = null!;
    private EFCoreAIConversationRepository _conversations = null!;
    private EFCoreAIConversationShareRepository _shares = null!;

    private string BeforeCollaboration => provider == "SqlServer"
        ? "20261020132135_UmbracoAIConversations_AddShares"
        : "20261020132143_UmbracoAIConversations_AddShares";

    [SetUp]
    public async Task CreateDatabase()
    {
        var name = $"uai_pins_{Guid.NewGuid():N}";
        if (provider == "SqlServer")
        {
            _server = Environment.GetEnvironmentVariable(ConnectionVariable);
            if (string.IsNullOrWhiteSpace(_server))
            {
                Assert.Ignore($"Set {ConnectionVariable} to run the SQL Server pin and archive tests.");
            }

            await ExecuteOnServerAsync($"CREATE DATABASE [{name}];");
            _database = name;
            _connectionString = new SqlConnectionStringBuilder(_server) { InitialCatalog = name }.ToString();
            _providerName = "Microsoft.Data.SqlClient";
        }
        else
        {
            _database = Path.Combine(Path.GetTempPath(), $"{name}.db");
            _connectionString = new SqliteConnectionStringBuilder { DataSource = _database, Pooling = false }.ToString();
            _providerName = "Microsoft.Data.Sqlite";
        }

        // Transactions as the CMS opens them: deferred on SQLite, so a read before a write takes no lock.
        var scopes = new TransactionScopeProvider(
            CreateContext,
            connection => connection is SqliteConnection sqlite
                ? sqlite.BeginTransaction(deferred: true)
                : connection.BeginTransaction());
        _conversations = new EFCoreAIConversationRepository(
            scopes,
            new AIConversationEntityFactory(Mock.Of<IAIEditableModelSerializer>(), new AIContextResourceTypeCollection(() => [])));
        _shares = new EFCoreAIConversationShareRepository(scopes);
    }

    [TearDown]
    public async Task DropDatabase()
    {
        if (_database is null)
        {
            return;
        }

        if (provider == "SqlServer")
        {
            SqlConnection.ClearAllPools();
            await ExecuteOnServerAsync($"ALTER DATABASE [{_database}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{_database}];");
        }
        else
        {
            File.Delete(_database);
        }

        _database = null;
    }

    [Test]
    public async Task ManyWritesByOnePersonAtOnce_LeaveOneRowWithBoth()
    {
        await MigrateAsync();
        var chat = await AddChatAsync("Chat");

        await Task.WhenAll(Enumerable.Range(0, 24).Select(i => Task.Run(() => i % 2 == 0
            ? _conversations.SetUserStateAsync(chat, _user, isPinned: true)
            : _conversations.SetUserStateAsync(chat, _user, isArchived: true))));

        await using var db = CreateContext();
        var row = await db.UserStates.SingleAsync();
        (row.IsPinned, row.IsArchived).ShouldBe((true, true));
    }

    [Test]
    public async Task ARowWithNothingLeftIsRemoved()
    {
        await MigrateAsync();
        var chat = await AddChatAsync("Chat");
        await _conversations.SetUserStateAsync(chat, _user, isPinned: true);

        await _conversations.SetUserStateAsync(chat, _user, isPinned: false);

        (await _conversations.GetUserStateAsync(chat, _user)).ShouldBeNull();
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task AnUpdateThatSaysNothingAboutTheArchive_KeepsOneMadeMeanwhile(bool forEveryone)
    {
        await MigrateAsync();
        var chat = await AddChatAsync("Chat");
        var read = (await _conversations.GetByIdAsync(chat))!;
        read.KeepsStoredArchive = true;
        if (forEveryone)
        {
            await _conversations.SetArchivedForEveryoneAsync(chat, _user, true);
        }
        else
        {
            await _conversations.SetUserStateAsync(chat, _user, isArchived: true);
        }

        await _conversations.UpdateAsync(read, _user, _ => { });

        await using var db = CreateContext();
        var entity = await db.Conversations.SingleAsync();
        var own = await db.UserStates.AnyAsync(u => u.IsArchived);
        (entity.IsArchived, own, read.IsArchived).ShouldBe((forEveryone, !forEveryone, true));
    }

    [Test]
    public async Task WritingForADeletedChatDoesNothing()
    {
        await MigrateAsync();

        await _conversations.SetUserStateAsync(Guid.NewGuid(), _user, isPinned: true);

        await using var db = CreateContext();
        (await db.UserStates.AnyAsync()).ShouldBeFalse();
    }

    [Test]
    public async Task DeletingTheChat_RemovesEveryonesRows()
    {
        await MigrateAsync();
        var chat = await AddChatAsync("Chat");
        await _conversations.SetUserStateAsync(chat, _user, isPinned: true);
        await _conversations.SetUserStateAsync(chat, _other, isArchived: true);

        await _conversations.DeleteAsync(chat, _user);

        await using var db = CreateContext();
        (await db.UserStates.AnyAsync()).ShouldBeFalse();
    }

    [Test]
    public async Task DeletingAUser_RemovesOnlyTheirRows()
    {
        await MigrateAsync();
        var chat = await AddChatAsync("Chat");
        await _conversations.SetUserStateAsync(chat, _user, isPinned: true);
        await _conversations.SetUserStateAsync(chat, _other, isPinned: true);

        await new AIUserDeletedConversationStateHandler(_conversations).HandleAsync(
            new UserDeletedNotification(Mock.Of<IUser>(u => u.Key == _other), new EventMessages()), default);

        await using var db = CreateContext();
        (await db.UserStates.SingleAsync()).UserKey.ShouldBe(_user);
    }

    [Test]
    public async Task ErasingAUsersData_RemovesOnlyTheirRows()
    {
        await MigrateAsync();
        var chat = await AddChatAsync("Chat");
        await _conversations.SetUserStateAsync(chat, _user, isPinned: true);
        await _conversations.SetUserStateAsync(chat, _other, isPinned: true);

        await new AIUserDataErasingConversationStateHandler(_conversations).HandleAsync(
            new AIUserDataErasingNotification(_other, new EventMessages()), default);

        await using var db = CreateContext();
        (await db.UserStates.SingleAsync()).UserKey.ShouldBe(_user);
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task TheList_PagesOverMixedRowsWithoutGapsOrRepeats(bool includeArchived)
    {
        await MigrateAsync();
        var (visible, pinned, mine, everyone) = await AddMixedChatsAsync(_user, _ => Task.CompletedTask);
        var expected = includeArchived ? visible.Concat(mine).Concat(everyone).ToList() : visible;

        var paged = new List<AIConversation>();
        for (var skip = 0; skip < expected.Count; skip += 4)
        {
            var (items, total) = await _conversations.GetPagedAsync(
                _user, skip, 4, new() { IncludeArchived = includeArchived });
            total.ShouldBe(expected.Count);
            paged.AddRange(items);
        }

        paged.Select(c => c.Id).ShouldBe(expected, ignoreOrder: true);
        paged.Where(c => c.IsPinned).Select(c => c.Id).ShouldBe(pinned.Intersect(expected), ignoreOrder: true);
        paged.Where(c => c.IsArchived).Select(c => c.Id).ShouldBe(expected.Except(visible), ignoreOrder: true);
        paged.Where(c => c.IsArchivedForEveryone).Select(c => c.Id)
            .ShouldBe(everyone.Intersect(expected), ignoreOrder: true);
    }

    [Test]
    public async Task TheListSearch_UsesTheCallersOwnArchive()
    {
        await MigrateAsync();
        var mine = await AddChatAsync("Budget mine");
        var listed = await AddChatAsync("Budget listed");
        await _conversations.SetUserStateAsync(mine, _user, isArchived: true);
        await _conversations.SetUserStateAsync(listed, _other, isArchived: true);

        foreach (var query in new AIConversationListQuery[] { new() { Search = "budget" }, new() { Filter = "budget" } })
        {
            var (items, total) = await _conversations.GetPagedAsync(_user, 0, 10, query);
            total.ShouldBe(1);
            items.Single().Id.ShouldBe(listed);
        }
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task SharedWithMe_PagesOverMixedRowsWithoutGapsOrRepeats(bool includeArchived)
    {
        await MigrateAsync();
        // Every share has the same date, so the chat decides the order.
        var (visible, pinned, mine, everyone) = await AddMixedChatsAsync(_other, ShareWithOtherAsync);
        var expected = includeArchived ? visible.Concat(mine).Concat(everyone).ToList() : visible;

        var paged = new List<AISharedConversationSummary>();
        for (var skip = 0; skip < expected.Count; skip += 4)
        {
            var (items, total) = await _shares.GetSharedWithUserPagedAsync(
                _other, skip, 4, includeArchived: includeArchived);
            total.ShouldBe(expected.Count);
            paged.AddRange(items);
        }

        paged.Select(c => c.ConversationId).ShouldBe(expected, ignoreOrder: true);
        paged.Where(c => c.IsPinned).Select(c => c.ConversationId)
            .ShouldBe(pinned.Intersect(expected), ignoreOrder: true);
        paged.Where(c => c.IsArchived).Select(c => c.ConversationId)
            .ShouldBe(expected.Except(visible), ignoreOrder: true);
        paged.Where(c => c.IsArchivedForEveryone).Select(c => c.ConversationId)
            .ShouldBe(everyone.Intersect(expected), ignoreOrder: true);
    }

    [Test]
    public async Task Upgrade_GivesEachPinToTheChatsOwnerAndKeepsArchives()
    {
        var seeded = await SeedReleasedSchemaAsync();

        await MigrateAsync();

        (await _conversations.GetUserStateAsync(seeded.Pinned, seeded.Owner)).ShouldBe(new AIConversationUserState(true, false));
        (await _conversations.GetUserStateAsync(seeded.Archived, seeded.Owner)).ShouldBeNull();
        (await _conversations.GetUserStateAsync(seeded.Both, seeded.Owner)).ShouldBe(new AIConversationUserState(true, false));
        (await _conversations.GetByIdAsync(seeded.Archived))!.IsArchivedForEveryone.ShouldBeTrue();
        (await _conversations.GetByIdAsync(seeded.Both))!.IsArchivedForEveryone.ShouldBeTrue();
        (await _conversations.GetByIdAsync(seeded.Pinned))!.IsArchivedForEveryone.ShouldBeFalse();

        await using var db = CreateContext();
        (await db.UserStates.CountAsync()).ShouldBe(2);
        (await db.Messages.CountAsync()).ShouldBe(1);
        (await db.ConversationShares.CountAsync()).ShouldBe(1);
    }

    [Test]
    public async Task Down_PutsTheOwnersPinsAndArchivesBackAndKeepsTheRows()
    {
        var seeded = await SeedReleasedSchemaAsync();
        await MigrateAsync();
        // Changed since the upgrade: a new pin, an archive of the owner's own, and someone else's rows.
        await _conversations.SetUserStateAsync(seeded.Plain, seeded.Owner, isPinned: true, isArchived: true);
        await _conversations.SetUserStateAsync(seeded.Archived, _other, isPinned: true);
        await _conversations.SetUserStateAsync(seeded.Pinned, seeded.Owner, isPinned: false);

        await using (var db = CreateContext())
        {
            await db.GetService<IMigrator>().MigrateAsync(BeforeCollaboration);
        }

        (await FlagsAsync(seeded.Plain)).ShouldBe((true, true));
        (await FlagsAsync(seeded.Pinned)).ShouldBe((false, false));
        (await FlagsAsync(seeded.Archived)).ShouldBe((false, true));
        (await FlagsAsync(seeded.Both)).ShouldBe((true, true));
        (await ScalarAsync("SELECT COUNT(*) FROM umbracoAIConversationsMessage")).ShouldBe(1);
        (await ScalarAsync("SELECT COUNT(*) FROM umbracoAIConversationsShare")).ShouldBe(1);

        // And up again, from what Down left.
        await MigrateAsync();
        (await _conversations.GetUserStateAsync(seeded.Plain, seeded.Owner)).ShouldBe(new AIConversationUserState(true, false));
    }

    // 6 untouched, 5 pinned by the reader, 4 archived by them, 3 archived for everyone, and a couple only
    // someone else pinned or archived.
    private async Task<(List<Guid> Visible, List<Guid> Pinned, List<Guid> Mine, List<Guid> Everyone)> AddMixedChatsAsync(
        Guid reader,
        Func<Guid, Task> then)
    {
        List<Guid> visible = [], pinned = [], mine = [], everyone = [];
        for (var i = 0; i < 20; i++)
        {
            var chat = await AddChatAsync("Same", everyone: i is >= 15 and < 18);
            await then(chat);
            switch (i)
            {
                case < 6:
                    visible.Add(chat);
                    break;
                case < 11:
                    await _conversations.SetUserStateAsync(chat, reader, isPinned: true);
                    visible.Add(chat);
                    pinned.Add(chat);
                    break;
                case < 15:
                    await _conversations.SetUserStateAsync(chat, reader, isArchived: true);
                    mine.Add(chat);
                    break;
                case < 18:
                    everyone.Add(chat);
                    break;
                default:
                    await _conversations.SetUserStateAsync(chat, Guid.NewGuid(), isPinned: true, isArchived: true);
                    visible.Add(chat);
                    break;
            }
        }

        return (visible, pinned, mine, everyone);
    }

    // Owned by the list's user.
    private async Task<Guid> AddChatAsync(string title, bool everyone = false)
    {
        var id = Guid.NewGuid();
        await using var db = CreateContext();
        db.Conversations.Add(new AIConversationEntity
        {
            Id = id,
            UserKey = _user,
            Title = title,
            IsArchived = everyone,
            DateCreated = Start,
            DateModified = Start,
        });
        await db.SaveChangesAsync();
        return id;
    }

    private async Task ShareWithOtherAsync(Guid chat)
    {
        await using var db = CreateContext();
        db.ConversationShares.Add(new AIConversationShareEntity
        {
            Id = Guid.NewGuid(),
            ConversationId = chat,
            SharedWithUserKey = _other,
            SharedByUserKey = _user,
            ScopeMode = (int)AIConversationShareScopeMode.Live,
            DateShared = Start,
        });
        await db.SaveChangesAsync();
    }

    private async Task<(Guid Owner, Guid Plain, Guid Pinned, Guid Archived, Guid Both)> SeedReleasedSchemaAsync()
    {
        Guid owner = Guid.NewGuid(), plain = Guid.NewGuid(), pinned = Guid.NewGuid(), archived = Guid.NewGuid(), both = Guid.NewGuid();
        await using var db = CreateContext();
        await db.GetService<IMigrator>().MigrateAsync(BeforeCollaboration);

        foreach (var (id, isPinned, isArchived) in new[]
                 {
                     (plain, false, false), (pinned, true, false), (archived, false, true), (both, true, true),
                 })
        {
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"INSERT INTO umbracoAIConversationsConversation (Id, UserKey, IsPinned, IsArchived, DateCreated, DateModified, Version) VALUES ({id}, {owner}, {isPinned}, {isArchived}, {Start}, {Start}, 1)");
        }

        await db.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO umbracoAIConversationsMessage (Id, ConversationId, Sequence, Role, ContentJson, SchemaVersion, DateCreated) VALUES ({Guid.NewGuid()}, {pinned}, 0, 'user', '[]', 1, {Start})");
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO umbracoAIConversationsShare (Id, ConversationId, SharedWithUserKey, SharedByUserKey, ScopeMode, DateShared) VALUES ({Guid.NewGuid()}, {pinned}, {Guid.NewGuid()}, {owner}, 1, {Start})");

        return (owner, plain, pinned, archived, both);
    }

    // The released columns, read without the current model.
    private async Task<(bool Pinned, bool Archived)> FlagsAsync(Guid chat)
    {
        await using var db = CreateContext();
        var flags = await db.Database
            .SqlQuery<int>($"SELECT CAST(IsPinned AS int) * 2 + CAST(IsArchived AS int) AS Value FROM umbracoAIConversationsConversation WHERE Id = {chat}")
            .ToListAsync();
        var value = flags.Single();
        return ((value & 2) != 0, (value & 1) != 0);
    }

    private async Task<int> ScalarAsync(string sql)
    {
        await using var db = CreateContext();
        await db.Database.OpenConnectionAsync();
        await using var command = db.Database.GetDbConnection().CreateCommand();
        command.CommandText = sql;
        return Convert.ToInt32(await command.ExecuteScalarAsync());
    }

    private async Task MigrateAsync()
    {
        await using var db = CreateContext();
        await db.Database.MigrateAsync();
    }

    private UmbracoAIConversationsDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<UmbracoAIConversationsDbContext>();
        UmbracoAIConversationsDbContext.ConfigureProvider(options, _connectionString, _providerName);
        return new UmbracoAIConversationsDbContext(options.Options);
    }

    private async Task ExecuteOnServerAsync(string sql)
    {
        await using var connection = new SqlConnection(_server);
        await connection.OpenAsync();
        await using var command = new SqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }
}
