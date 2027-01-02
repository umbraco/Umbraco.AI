using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

using NUnit.Framework;

using Shouldly;

using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Conversations.Persistence;
using Umbraco.AI.Agent.Conversations.Persistence.Conversations;
using Umbraco.Cms.Core.Configuration.Models;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Persistence.EFCore.Scoping;
using Umbraco.Cms.Tests.Common.Testing;
using Umbraco.Cms.Tests.Integration.Testing;
using Umbraco.Extensions;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Integration;

/// <summary>
/// MEM-15 AC2 against a real database: a revoked share (DateRevoked set) still counts as "ever shared".
/// Runs the real share repository on SQLite, against the real conversation migrations.
/// </summary>
[TestFixture]
[UmbracoTest(Database = UmbracoTestOptions.Database.NewEmptyPerTest)]
internal sealed class ShareRepositoryEverSharedTests : UmbracoIntegrationTest
{
    private readonly Guid _owner = Guid.NewGuid();

    private EFCoreAIConversationShareRepository _repository = null!;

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
    public async Task CreateRepository()
    {
        await using (var migrationContext = new UmbracoAIConversationsDbContext(BuildOptions()))
        {
            await migrationContext.Database.MigrateAsync();
        }

        _repository = new EFCoreAIConversationShareRepository(
            GetRequiredService<IEFCoreScopeProvider<UmbracoAIConversationsDbContext>>());
    }

    [Test]
    public async Task AnyByConversation_ActiveShare_ReturnsTrue()
    {
        Guid conversationId = await CreateConversationAsync();
        await _repository.SaveAsync(NewShare(conversationId, Guid.NewGuid()));

        (await _repository.AnyByConversationAsync(conversationId)).ShouldBeTrue();
    }

    [Test]
    public async Task AnyByConversation_OnlyShareRevoked_ReturnsTrue()
    {
        Guid conversationId = await CreateConversationAsync();
        Guid recipient = Guid.NewGuid();
        await _repository.SaveAsync(NewShare(conversationId, recipient));
        (await _repository.RevokeAsync(conversationId, _owner, recipient)).ShouldBeTrue();
        (await _repository.GetActiveByConversationAsync(conversationId)).ShouldBeEmpty();

        (await _repository.AnyByConversationAsync(conversationId)).ShouldBeTrue();
    }

    [Test]
    public async Task AnyByConversation_NeverSharedConversation_ReturnsFalse()
    {
        Guid conversationId = await CreateConversationAsync();
        await _repository.SaveAsync(NewShare(await CreateConversationAsync(), Guid.NewGuid()));

        (await _repository.AnyByConversationAsync(conversationId)).ShouldBeFalse();
    }

    private AIConversationShare NewShare(Guid conversationId, Guid recipient) => new()
    {
        ConversationId = conversationId,
        SharedWithUserKey = recipient,
        SharedByUserKey = _owner,
        ScopeMode = AIConversationShareScopeMode.Live,
    };

    private async Task<Guid> CreateConversationAsync()
    {
        var id = Guid.NewGuid();
        await using var db = new UmbracoAIConversationsDbContext(BuildOptions());
        db.Conversations.Add(new AIConversationEntity
        {
            Id = id,
            UserKey = _owner,
            DateCreated = DateTime.UtcNow,
            DateModified = DateTime.UtcNow,
        });
        await db.SaveChangesAsync();
        return id;
    }

    private DbContextOptions<UmbracoAIConversationsDbContext> BuildOptions()
    {
        ConnectionStrings connection = GetRequiredService<IOptionsMonitor<ConnectionStrings>>().CurrentValue;
        var optionsBuilder = new DbContextOptionsBuilder<UmbracoAIConversationsDbContext>();
        UmbracoAIConversationsDbContext.ConfigureProvider(optionsBuilder, connection.ConnectionString, connection.ProviderName);
        return optionsBuilder.Options;
    }
}
