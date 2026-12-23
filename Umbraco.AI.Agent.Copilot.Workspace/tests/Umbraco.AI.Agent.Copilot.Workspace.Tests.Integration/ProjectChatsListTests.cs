using System.Globalization;

using Microsoft.Data.SqlClient;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

using Moq;

using NUnit.Framework;

using Shouldly;

using Umbraco.AI.Agent.Conversations.Core.Access;
using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Conversations.Persistence;
using Umbraco.AI.Agent.Conversations.Persistence.Conversations;
using Umbraco.AI.Agent.Conversations.Persistence.Projects;
using Umbraco.AI.Agent.Copilot.Workspace.Tests.Integration.Fixtures;
using Umbraco.AI.Core.Contexts.ResourceTypes;
using Umbraco.AI.Core.EditableModels;
using Umbraco.Cms.Core;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Integration;

/// <summary>
/// The filters, orders and paging of the chat list, and the "shared" flags read with it, against the real
/// migrations on both providers, which compare and sort text differently.
/// </summary>
/// <remarks>The SQL Server run is opt-in, like <see cref="SqlServerAttachmentLockTests"/>.</remarks>
[TestFixture("Sqlite")]
[TestFixture("SqlServer")]
internal sealed class ProjectChatsListTests(string provider)
{
    private const string ConnectionVariable = "UMBRACO_AI_TEST_SQLSERVER";
    private static readonly DateTime Start = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    private readonly Guid _user = Guid.NewGuid();
    private readonly Guid _other = Guid.NewGuid();
    private readonly Guid _project = Guid.NewGuid();

    private string? _server;
    private string? _database;
    private string _connectionString = null!;
    private string _providerName = null!;
    private EFCoreAIConversationRepository _conversations = null!;
    private EFCoreAIProjectRepository _projects = null!;

    [SetUp]
    public async Task CreateDatabase()
    {
        var name = $"uai_list_{Guid.NewGuid():N}";
        if (provider == "SqlServer")
        {
            _server = Environment.GetEnvironmentVariable(ConnectionVariable);
            if (string.IsNullOrWhiteSpace(_server))
            {
                Assert.Ignore($"Set {ConnectionVariable} to run the SQL Server list tests.");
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

        await using (var db = CreateContext())
        {
            await db.Database.MigrateAsync();
        }

        var scopes = new TransactionScopeProvider(CreateContext, connection => connection.BeginTransaction());
        var serializer = Mock.Of<IAIEditableModelSerializer>();
        var resourceTypes = new AIContextResourceTypeCollection(() => []);
        _conversations = new EFCoreAIConversationRepository(scopes, new AIConversationEntityFactory(serializer, resourceTypes));
        _projects = new EFCoreAIProjectRepository(scopes, new AIProjectFactory(serializer, resourceTypes));

        await AddProjectAsync(_project, _user);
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

    [TestCase("budget", new[] { "Budget 2026", "Q3 BUDGET" })]
    [TestCase("BuDgEt", new[] { "Budget 2026", "Q3 BUDGET" })]
    [TestCase("ærø", new[] { "Tur til Ærø" })]
    [TestCase("ÆRØ", new[] { "Tur til Ærø" })]
    [TestCase("%", new[] { "100% done" })]
    [TestCase("_", new[] { "snake_case" })]
    [TestCase("[", new[] { "[draft] notes" })]
    [TestCase("*", new[] { "a*b?c" })]
    [TestCase("?", new[] { "a*b?c" })]
    [TestCase("\\", new[] { @"c:\temp" })]
    [TestCase("'", new[] { "Anna's" })]
    [TestCase("nothing like this", new string[0])]
    public async Task Filter_MatchesTitlesIgnoringCaseWithEveryCharacterPlain(string filter, string[] expected)
    {
        foreach (var title in new[]
                 {
                     "Budget 2026", "Q3 BUDGET", "Tur til Ærø", "100% done", "snake_case", "snakeXcase",
                     "[draft] notes", "a*b?c", @"c:\temp", "Anna's",
                 })
        {
            await AddChatAsync(title);
        }

        await AddChatAsync(null);

        (await TitlesAsync(new() { Filter = filter })).ShouldBe(expected, ignoreOrder: true);
    }

    // The CMS sets the request culture from the user's language, and Turkish lowers "I" to a dotless one.
    [Test]
    public async Task Filter_UnderATurkishCulture_StillFindsACapitalI()
    {
        await AddChatAsync("Iris");
        var culture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("tr-TR");
        try
        {
            (await TitlesAsync(new() { Filter = "IRIS" })).ShouldBe(["Iris"]);
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    [Test]
    public async Task Filter_LongerThanAnyTitle_MatchesNothing()
    {
        await AddChatAsync("Budget");

        (await TitlesAsync(new() { Filter = new string('?', 40_000) })).ShouldBeEmpty();
    }

    [Test]
    public async Task Filter_DoesNotMatchMessageContent()
    {
        var chat = await AddChatAsync("Holiday");
        await _conversations.AddMessagesAsync(
            chat,
            [new AIMessage { Id = Guid.NewGuid(), Role = "user", ContentJson = "{}", ContentText = "budget", SenderUserKey = _user }]);

        (await TitlesAsync(new() { Filter = "budget" })).ShouldBeEmpty();
    }

    [Test]
    public async Task StartedByMe_HoldsOnlyTheUsersOwnChats()
    {
        await AddChatAsync("Mine");
        await AddChatAsync("Theirs", starter: _other);
        await AddChatAsync("Loose", project: false);

        (await TitlesAsync(new() { StartedByMe = true })).ShouldBe(["Mine", "Loose"], ignoreOrder: true);
    }

    // Name and date order disagree in every pair, and "apple" has a newer message than any created date.
    [TestCase(AIConversationOrderBy.LastActivity, null, new[] { "apple", "cherry", "Banana" })]
    [TestCase(AIConversationOrderBy.LastActivity, Direction.Ascending, new[] { "Banana", "cherry", "apple" })]
    [TestCase(AIConversationOrderBy.LastActivity, Direction.Descending, new[] { "apple", "cherry", "Banana" })]
    [TestCase(AIConversationOrderBy.Name, null, new[] { "apple", "Banana", "cherry" })]
    [TestCase(AIConversationOrderBy.Name, Direction.Ascending, new[] { "apple", "Banana", "cherry" })]
    [TestCase(AIConversationOrderBy.Name, Direction.Descending, new[] { "cherry", "Banana", "apple" })]
    [TestCase(AIConversationOrderBy.Created, null, new[] { "cherry", "Banana", "apple" })]
    [TestCase(AIConversationOrderBy.Created, Direction.Ascending, new[] { "apple", "Banana", "cherry" })]
    [TestCase(AIConversationOrderBy.Created, Direction.Descending, new[] { "cherry", "Banana", "apple" })]
    public async Task OrderBy_SortsTheWholeList(AIConversationOrderBy orderBy, Direction? direction, string[] expected)
    {
        await AddChatAsync("apple", created: 1, lastMessage: 10);
        await AddChatAsync("Banana", created: 2);
        await AddChatAsync("cherry", created: 3);

        (await TitlesAsync(new() { OrderBy = orderBy, OrderDirection = direction })).ShouldBe(expected);
    }

    [TestCase(AIConversationOrderBy.LastActivity, null)]
    [TestCase(AIConversationOrderBy.LastActivity, Direction.Ascending)]
    [TestCase(AIConversationOrderBy.Name, null)]
    [TestCase(AIConversationOrderBy.Name, Direction.Descending)]
    [TestCase(AIConversationOrderBy.Created, null)]
    [TestCase(AIConversationOrderBy.Created, Direction.Ascending)]
    public async Task Paging_OverTies_HasNoGapsOrRepeats(AIConversationOrderBy orderBy, Direction? direction)
    {
        var added = new List<Guid>();
        for (var i = 0; i < 23; i++)
        {
            added.Add(await AddChatAsync("Same", created: 1));
        }

        var query = new AIConversationListQuery { ProjectId = _project, OrderBy = orderBy, OrderDirection = direction };
        var whole = (await _conversations.GetPagedAsync(_user, 0, 50, query)).Items.Select(c => c.Id).ToList();
        var paged = new List<Guid>();
        for (var skip = 0; skip < 23; skip += 5)
        {
            var (items, total) = await _conversations.GetPagedAsync(_user, skip, 5, query);
            total.ShouldBe(23);
            paged.AddRange(items.Select(c => c.Id));
        }

        // Every row ties on the sort value, so the id decides, in the same direction.
        paged.ShouldBe(whole);
        added.Count.ShouldBe(23);
        var ascending = direction is { } chosen ? chosen == Direction.Ascending : orderBy == AIConversationOrderBy.Name;
        await using var db = CreateContext();
        var byId = db.Conversations.Select(c => c.Id);
        paged.ShouldBe(await (ascending ? byId.OrderBy(id => id) : byId.OrderByDescending(id => id)).ToListAsync());
    }

    [Test]
    public async Task Total_CountsOnlyWhatTheFiltersLeave()
    {
        await AddChatAsync("Budget");
        await AddChatAsync("Budget too", starter: _other);
        await AddChatAsync("Holiday");

        var (items, total) = await _conversations.GetPagedAsync(
            _user, 0, 1, new() { Filter = "budget", StartedByMe = true });

        total.ShouldBe(1);
        items.Single().Title.ShouldBe("Budget");
    }

    [Test]
    public async Task ProjectTheUserHasNoAccessTo_GivesAnEmptyPage()
    {
        var theirs = Guid.NewGuid();
        await AddProjectAsync(theirs, _other);
        await AddChatAsync("Secret", starter: _other, projectId: theirs);
        await AddChatAsync("Mine");

        var (items, total) = await _conversations.GetPagedAsync(_user, 0, 10, new() { ProjectId = theirs });

        items.ShouldBeEmpty();
        total.ShouldBe(0);
    }

    [TestCase(false, true)]
    [TestCase(true, false)]
    public async Task HasActiveShares_Chat_IsReadById(bool revoked, bool expected)
    {
        var chat = await AddChatAsync("Chat");
        await ShareChatAsync(chat, revoked);

        (await _conversations.GetByIdAsync(chat))!.HasActiveShares.ShouldBe(expected);
    }

    [TestCase(false, true)]
    [TestCase(true, false)]
    public async Task HasActiveShares_Project_IsReadByIdAndInTheList(bool revoked, bool expected)
    {
        await ShareProjectAsync(revoked);

        (await _projects.GetByIdAsync(_project))!.HasActiveShares.ShouldBe(expected);
        (await _projects.GetPagedAsync(_user, 0, 10)).Items.Single().HasActiveShares.ShouldBe(expected);
    }

    private async Task<List<string?>> TitlesAsync(AIConversationListQuery query)
        => (await _conversations.GetPagedAsync(_user, 0, 100, query)).Items.Select(c => c.Title).ToList();

    [Test]
    public async Task ListReader_GivesTheOneChatAsThatPersonsListHasIt()
    {
        await AddChatAsync("Another");
        await AddChatAsync("Wanted");
        var wanted = (await _conversations.GetPagedAsync(_user, 0, 100, new() { ProjectId = _project })).Items.Single(c => c.Title == "Wanted");
        await _conversations.SetUserStateAsync(wanted.Id, _user, isPinned: true);

        var row = await new AIConversationListReader(_conversations).GetAsync(wanted.Id, _project, _user);

        row.ShouldNotBeNull();
        row.Id.ShouldBe(wanted.Id);
        row.IsPinned.ShouldBeTrue();
        row.Access.ShouldBe(AIConversationAccessLevel.Owner);
    }

    [Test]
    public async Task ListReader_ForSomeoneWhoseListDoesNotHaveTheChat_GivesNothing()
    {
        await AddChatAsync("Wanted");
        var wanted = (await _conversations.GetPagedAsync(_user, 0, 100, new() { ProjectId = _project })).Items.Single();

        (await new AIConversationListReader(_conversations).GetAsync(wanted.Id, _project, _other)).ShouldBeNull();
    }

    private async Task AddProjectAsync(Guid id, Guid owner)
    {
        await using var db = CreateContext();
        db.Projects.Add(new AIProjectEntity
        {
            Id = id,
            UserKey = owner,
            Name = "Project",
            DateCreated = Start,
            DateModified = Start,
        });
        await db.SaveChangesAsync();
    }

    // Times are minutes after Start.
    private async Task<Guid> AddChatAsync(
        string? title,
        Guid? starter = null,
        bool project = true,
        Guid? projectId = null,
        int created = 0,
        int? lastMessage = null)
    {
        var id = Guid.NewGuid();
        await using var db = CreateContext();
        db.Conversations.Add(new AIConversationEntity
        {
            Id = id,
            UserKey = starter ?? _user,
            ProjectId = project ? projectId ?? _project : null,
            Title = title,
            DateCreated = Start.AddMinutes(created),
            DateModified = Start.AddMinutes(created),
            LastMessageAt = lastMessage is { } minutes ? Start.AddMinutes(minutes) : null,
        });
        await db.SaveChangesAsync();
        return id;
    }

    private async Task ShareChatAsync(Guid chat, bool revoked)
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
            DateRevoked = revoked ? Start : null,
        });
        await db.SaveChangesAsync();
    }

    private async Task ShareProjectAsync(bool revoked)
    {
        await using var db = CreateContext();
        db.ProjectShares.Add(new AIProjectShareEntity
        {
            Id = Guid.NewGuid(),
            ProjectId = _project,
            SharedWithUserKey = _other,
            SharedByUserKey = _user,
            ScopeMode = (int)AIConversationShareScopeMode.Live,
            DateShared = Start,
            DateRevoked = revoked ? Start : null,
        });
        await db.SaveChangesAsync();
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
