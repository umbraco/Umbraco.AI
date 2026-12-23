using Microsoft.EntityFrameworkCore;

using Moq;

using NUnit.Framework;

using Shouldly;

using Umbraco.AI.Agent.Conversations.Persistence;
using Umbraco.AI.Agent.Conversations.Persistence.Conversations;
using Umbraco.AI.Agent.Copilot.Workspace.Tests.Integration.Fixtures;
using Umbraco.AI.Core.Contexts.ResourceTypes;
using Umbraco.AI.Core.EditableModels;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Integration;

/// <summary>
/// On SQLite the CMS opens transactions deferred. A write scope that reads first takes a WAL snapshot, so
/// when another connection commits before the scope writes, the write fails with SQLITE_BUSY_SNAPSHOT (517).
/// This test commits from a second connection right after the scope's first command and expects the write to still succeed.
/// The turn's session state save is used because AddMessagesAsync retries on a failed write, which would mask
/// the failure (after a command timeout) instead of showing it.
/// </summary>
[TestFixture]
internal sealed class EFCoreSqliteWriteFirstTests
{
    private SqliteWalConversationDatabase _database = null!;

    [SetUp]
    public void SetUp() => _database = new SqliteWalConversationDatabase();

    [TearDown]
    public void TearDown() => _database.Dispose();

    [Test]
    public async Task Conversation_UpdateSessionStateJsonAsync_SucceedsWhenAnotherConnectionCommitsFirst()
    {
        // Arrange
        var conversationId = Guid.NewGuid();
        await using (UmbracoAIConversationsDbContext seed = _database.CreateContext())
        {
            seed.Conversations.Add(new AIConversationEntity
            {
                Id = conversationId,
                UserKey = Guid.NewGuid(),
                DateCreated = DateTime.UtcNow,
                DateModified = DateTime.UtcNow,
            });
            await seed.SaveChangesAsync();
        }

        var repository = new EFCoreAIConversationRepository(
            _database.CreateScopeProvider(),
            new AIConversationEntityFactory(
                Mock.Of<IAIEditableModelSerializer>(),
                new AIContextResourceTypeCollection(() => [])));
        _database.ArmInterference();

        // Act
        await repository.UpdateSessionStateJsonAsync(conversationId, (_, _) => "{\"state\":1}");

        // Assert
        (await _database.WaitForInterferenceAsync()).ShouldBeTrue();
        await using UmbracoAIConversationsDbContext verify = _database.CreateContext();
        (await verify.Conversations.AsNoTracking().SingleAsync(c => c.Id == conversationId)).SessionStateJson.ShouldBe("{\"state\":1}");
    }
}
