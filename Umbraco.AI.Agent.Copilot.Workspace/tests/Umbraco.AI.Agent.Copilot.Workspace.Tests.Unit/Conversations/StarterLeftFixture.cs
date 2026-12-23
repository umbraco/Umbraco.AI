using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

using Moq;

using Umbraco.AI.Agent.Conversations.Core.Access;
using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Conversations.Core.Projects;
using Umbraco.AI.Agent.Conversations.Persistence;
using Umbraco.AI.Agent.Conversations.Persistence.Conversations;
using Umbraco.AI.Agent.Conversations.Persistence.Projects;
using Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Fixtures;
using Umbraco.AI.Agent.Core.FileStore;
using Umbraco.AI.Agent.Core.Memory;
using Umbraco.AI.Core.Contexts.ResourceTypes;
using Umbraco.AI.Core.EditableModels;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Scoping;
using Umbraco.Cms.Core.Security;
using Umbraco.Cms.Core.Services;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Conversations;

// How the person who started a chat stops being a collaborator on its project.
public enum Departure
{
    Left,
    Removed,
    SharingStopped,
    MadeViewer,
}

// A project owned by ProjectOwner with Starter and Member as collaborators, and a chat Starter started in it,
// with the real services over the real repositories on an in-memory SQLite database.
internal sealed class StarterLeftFixture : IDisposable
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private readonly Mock<IUser> _user = new();

    public Guid ProjectOwner { get; } = Guid.NewGuid();

    public Guid Starter { get; } = Guid.NewGuid();

    public Guid Member { get; } = Guid.NewGuid();

    public Guid ProjectId { get; private set; }

    public Guid ChatId { get; private set; }

    public EFCoreAIConversationRepository Conversations { get; }

    public EFCoreAIConversationShareRepository Shares { get; }

    public EFCoreAIProjectRepository Projects { get; }

    public EFCoreAIProjectShareRepository ProjectShares { get; }

    private StarterLeftFixture()
    {
        _connection.Open();
        using (UmbracoAIConversationsDbContext db = CreateContext())
        {
            db.Database.EnsureCreated();
        }

        var scopes = new TestEFCoreScopeProvider(CreateContext);
        var serializer = Mock.Of<IAIEditableModelSerializer>();
        var resourceTypes = new AIContextResourceTypeCollection(() => []);
        Conversations = new EFCoreAIConversationRepository(scopes, new AIConversationEntityFactory(serializer, resourceTypes));
        Shares = new EFCoreAIConversationShareRepository(scopes);
        Projects = new EFCoreAIProjectRepository(scopes, new AIProjectFactory(serializer, resourceTypes));
        ProjectShares = new EFCoreAIProjectShareRepository(scopes);
    }

    public static async Task<StarterLeftFixture> CreateAsync()
    {
        var fixture = new StarterLeftFixture();
        fixture.ProjectId = (await fixture.Projects.SaveAsync(
            new AIProject { Name = "P", UserKey = fixture.ProjectOwner }, _ => { })).Id;
        await fixture.ShareProjectAsync(fixture.Starter);
        await fixture.ShareProjectAsync(fixture.Member);
        fixture.ChatId = (await fixture.Conversations.CreateAsync(
            new AIConversation { UserKey = fixture.Starter, ProjectId = fixture.ProjectId, Title = "Chat" })).Id;
        await fixture.Conversations.AddMessagesAsync(
            fixture.ChatId,
            [new AIMessage { Id = Guid.NewGuid(), Role = "user", ContentJson = "{}", SenderUserKey = fixture.Starter }]);
        return fixture;
    }

    public Task ShareProjectAsync(Guid userKey, AIConversationShareScopeMode mode = AIConversationShareScopeMode.Collaborative)
        => ProjectShares.SaveAsync(new AIProjectShare
        {
            ProjectId = ProjectId,
            SharedWithUserKey = userKey,
            SharedByUserKey = ProjectOwner,
            ScopeMode = mode,
        });

    public async Task DepartAsync(Departure departure)
    {
        switch (departure)
        {
            case Departure.Left:
                await ProjectShares.LeaveAsync(ProjectId, Starter);
                break;
            case Departure.Removed:
                await ProjectShares.RevokeAsync(ProjectId, ProjectOwner, Starter);
                break;
            case Departure.SharingStopped:
                await ProjectShares.RevokeAllAsync(ProjectId, ProjectOwner);
                break;
            case Departure.MadeViewer:
                await ShareProjectAsync(Starter, AIConversationShareScopeMode.Live);
                break;
        }
    }

    // A share row for the project's own owner, which no write here makes.
    public void AddOwnerShareRow()
    {
        using UmbracoAIConversationsDbContext db = CreateContext();
        db.ProjectShares.Add(new AIProjectShareEntity
        {
            Id = Guid.NewGuid(),
            ProjectId = ProjectId,
            SharedWithUserKey = ProjectOwner,
            SharedByUserKey = ProjectOwner,
            ScopeMode = (int)AIConversationShareScopeMode.Collaborative,
            DateShared = DateTime.UtcNow,
        });
        db.SaveChanges();
    }

    // Rows as they were stored before senders were recorded.
    public void ClearSenders()
    {
        using UmbracoAIConversationsDbContext db = CreateContext();
        db.Messages.ExecuteUpdate(s => s.SetProperty(m => m.SenderUserKey, (Guid?)null));
    }

    public StarterLeftFixture SignIn(Guid userKey)
    {
        _user.Setup(u => u.Key).Returns(userKey);
        return this;
    }

    private IBackOfficeSecurityAccessor Accessor
    {
        get
        {
            var security = new Mock<IBackOfficeSecurity>();
            security.Setup(s => s.CurrentUser).Returns(_user.Object);
            return Mock.Of<IBackOfficeSecurityAccessor>(a => a.BackOfficeSecurity == security.Object);
        }
    }

    public AIConversationAccessService Access => new(Conversations, Shares, Projects, ProjectShares);

    public AIConversationService Service
        => new(
            Conversations,
            Mock.Of<IAIFileStore>(),
            Accessor,
            Mock.Of<IEventAggregator>(),
            ResentTurnFixtures.Repairer(Conversations),
            Access,
            TestRedactor.Create(),
            TestAttachmentGuard.Unused(), TestRunLock.Free(), new Mock<ICoreScopeProvider>().Object);

    public AIConversationShareService ShareService
        => ShareServiceFactory.Create(Shares, Service, Accessor, Mock.Of<IEventAggregator>(), Conversations, Access);

    public AIProjectService ProjectService
        => new(Projects, Accessor, Mock.Of<IEventAggregator>(), Access, TestAttachmentGuard.Unused(), new Mock<ICoreScopeProvider>().Object);

    public AIProjectShareService ProjectShareService(IUserService users)
        => new(
            ProjectShares,
            Projects,
            ProjectService,
            Access,
            users,
            Accessor,
            Mock.Of<IEventAggregator>(),
            Mock.Of<ICoreScopeProvider>());

    // What the list endpoint returns the user.
    public async Task<IReadOnlyList<Guid>> ListAsync(Guid userKey)
        => (await Conversations.GetPagedAsync(userKey, 0, 50)).Items.Select(c => c.Id).ToList();

    public void Dispose() => _connection.Dispose();

    private UmbracoAIConversationsDbContext CreateContext()
        => new(new DbContextOptionsBuilder<UmbracoAIConversationsDbContext>().UseSqlite(_connection).Options);
}
