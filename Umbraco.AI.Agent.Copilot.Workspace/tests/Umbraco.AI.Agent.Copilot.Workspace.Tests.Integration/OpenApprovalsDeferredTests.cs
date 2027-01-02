using Microsoft.Extensions.AI;

using Moq;

using NUnit.Framework;

using Shouldly;

using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Conversations.Persistence.Conversations;
using Umbraco.AI.Agent.Copilot.Workspace.Tests.Integration.Fixtures;
using Umbraco.AI.Core.Contexts.ResourceTypes;
using Umbraco.AI.Core.EditableModels;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Integration;

/// <summary>
/// The read of who waits to approve something, with the deferred transactions the CMS opens on SQLite.
/// </summary>
[TestFixture]
internal sealed class OpenApprovalsDeferredTests
{
    private SqliteWalConversationDatabase _database = null!;

    [SetUp]
    public void SetUp() => _database = new SqliteWalConversationDatabase();

    [TearDown]
    public void TearDown() => _database.Dispose();

    [Test]
    public async Task OpenApprovals_ReadASavedRequest()
    {
        var owner = Guid.NewGuid();
        var repository = new EFCoreAIConversationRepository(
            _database.CreateScopeProvider(),
            new AIConversationEntityFactory(
                Mock.Of<IAIEditableModelSerializer>(),
                new AIContextResourceTypeCollection(() => [])));
        var chat = (await repository.CreateAsync(new AIConversation { UserKey = owner, Title = "Chat" })).Id;
        var request = new ToolApprovalRequestContent("ficc_call", new FunctionCallContent("call", "pay"));
        await repository.AddMessagesAsync(chat,
        [
            new AIMessage
            {
                Id = Guid.NewGuid(),
                ConversationId = chat,
                Role = "assistant",
                ContentJson = AIStoredMessageMapper.Serialize(new ChatMessage(ChatRole.Assistant, [request])),
                DateCreated = DateTime.UtcNow,
            },
        ]);

        (await repository.GetOpenApprovalsAsync(chat))
            .Select(a => (a.AskerUserKey, a.ToolCallId))
            .ShouldBe([(owner, "call")]);
    }
}
