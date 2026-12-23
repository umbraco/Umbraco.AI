using System.Runtime.CompilerServices;

using Microsoft.Agents.AI;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

using Moq;

using NUnit.Framework;

using Shouldly;

using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Conversations.Persistence;
using Umbraco.AI.Agent.Conversations.Persistence.Conversations;
using Umbraco.AI.Agent.Core.FileStore;
using Umbraco.AI.Core.Contexts.ResourceTypes;
using Umbraco.AI.Core.EditableModels;
using Umbraco.AI.Core.RuntimeContext;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Persistence.EFCore.Scoping;
using Umbraco.Cms.Tests.Common.Testing;
using Umbraco.Cms.Tests.Integration.Testing;
using Umbraco.Extensions;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Integration;

/// <summary>
/// Redoing a turn that asked for approval, with the real repository and history provider on SQLite and the real
/// agent and function invoker: everything after the person's message goes, the approval request and its answer
/// included, so the tool only runs again on a new approval.
/// </summary>
[TestFixture]
[UmbracoTest(Database = UmbracoTestOptions.Database.NewEmptyPerTest)]
internal sealed class RedoApprovedTurnTests : UmbracoIntegrationTest
{
    private const string CallId = "call-delete";

    private EFCoreAIConversationRepository _repository = null!;
    private ConversationChatHistoryProvider _provider = null!;
    private Guid _chat;
    private int _toolRuns;
    private Dictionary<string, object?>? _callArguments;

    // GlobalSetupTeardown is not discovered from the referenced package, so supply the test-database
    // settings directly (same as AmbientScopeRaceTests).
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
    public async Task CreateChat()
    {
        await using (var db = GetRequiredService<IDbContextFactory<UmbracoAIConversationsDbContext>>().CreateDbContext())
        {
            await db.Database.MigrateAsync();
        }

        _toolRuns = 0;
        _callArguments = new Dictionary<string, object?> { ["id"] = "42" };
        _repository = new EFCoreAIConversationRepository(
            GetRequiredService<IEFCoreScopeProvider<UmbracoAIConversationsDbContext>>(),
            new AIConversationEntityFactory(
                Mock.Of<IAIEditableModelSerializer>(),
                new AIContextResourceTypeCollection(() => [])));
        _provider = new ConversationChatHistoryProvider(
            _repository,
            Mock.Of<IAIFileStore>(),
            Mock.Of<IAIRuntimeContextAccessor>(),
            NullLogger<ConversationChatHistoryProvider>.Instance,
            new AIRepeatedTurnRepairer(_repository, NullLogger<AIRepeatedTurnRepairer>.Instance));

        _chat = (await _repository.CreateAsync(new AIConversation { UserKey = Guid.NewGuid(), Title = "Chat" })).Id;
    }

    [Test]
    public async Task RedoingAnApprovedTurn_AsksAgainAndRunsNothingUntilApproved()
    {
        await RunAsync(Question("delete 42"));
        await RunAsync(Answer(await OpenRequestAsync(), approved: true));
        _toolRuns.ShouldBe(1);

        await _repository.DeleteMessagesAfterLastUserMessageAsync(_chat);
        await RunAsync();

        _toolRuns.ShouldBe(1);
        (await StoredApprovalsAsync()).ShouldBe([typeof(ToolApprovalRequestContent)]);

        await RunAsync(Answer(await OpenRequestAsync(), approved: true));
        _toolRuns.ShouldBe(2);
    }

    // The invoker marks the stored answer to a call with no arguments as already handled, so there a redo that
    // kept the answer failed instead of running the tool.
    [Test]
    public async Task RedoingAnApprovedTurn_WhoseCallHadNoArguments_AsksAgain()
    {
        _callArguments = null;
        await RunAsync(Question("delete it"));
        await RunAsync(Answer(await OpenRequestAsync(), approved: true));

        await _repository.DeleteMessagesAfterLastUserMessageAsync(_chat);
        await RunAsync();

        _toolRuns.ShouldBe(1);
        (await StoredApprovalsAsync()).ShouldBe([typeof(ToolApprovalRequestContent)]);
    }

    [Test]
    public async Task RedoingADeniedTurn_LeavesNeitherTheRequestNorTheAnswer()
    {
        await RunAsync(Question("delete 42"));
        await RunAsync(Answer(await OpenRequestAsync(), approved: false));

        await _repository.DeleteMessagesAfterLastUserMessageAsync(_chat);

        (await StoredTextsAsync()).ShouldBe(["delete 42"]);
        _toolRuns.ShouldBe(0);
    }

    // A new message while an approval is still open denies it, after that message (AIApprovalDenialHelper).
    [Test]
    public async Task RedoingTheTurnThatDeniedAnAbandonedApproval_NeverRunsTheTool()
    {
        await RunAsync(Question("delete 42"));
        await RunAsync(Question("never mind"), Answer(await OpenRequestAsync(), approved: false));

        await _repository.DeleteMessagesAfterLastUserMessageAsync(_chat);
        (await StoredTextsAsync()).Last().ShouldBe("never mind");
        await RunAsync(Answer(await OpenRequestAsync(), approved: false));

        _toolRuns.ShouldBe(0);
    }

    [Test]
    public async Task SeveralAnswersInOneTurn_AreAllRemoved_AndEarlierTurnsStay()
    {
        await StoreAsync(
            Question("first"),
            AnswerFor("a"),
            Reply("one"),
            Question("second"),
            AnswerFor("b"),
            AnswerFor("c"),
            Reply("two"));

        (await _repository.DeleteMessagesAfterLastUserMessageAsync(_chat)).ShouldBe(3);

        (await StoredTextsAsync()).ShouldBe(["first", string.Empty, "one", "second"]);
    }

    [Test]
    public async Task AMessageHoldingBothTextAndAnAnswer_IsThePersonsMessage()
    {
        var mixed = new ChatMessage(ChatRole.User, [.. AnswerFor("a").Contents, new TextContent("and then stop")]);
        await StoreAsync(Question("first"), mixed, Reply("ok"));

        (await _repository.DeleteMessagesAfterLastUserMessageAsync(_chat)).ShouldBe(1);

        (await StoredTextsAsync()).ShouldBe(["first", "and then stop"]);
    }

    [Test]
    public async Task AMessageWithOnlyAnAttachment_IsThePersonsMessage()
    {
        var attachment = new ChatMessage(ChatRole.User, [new UriContent(new Uri("urn:file:1"), "image/png")]);
        await StoreAsync(Question("first"), Reply("one"), attachment, Reply("two"));

        (await _repository.DeleteMessagesAfterLastUserMessageAsync(_chat)).ShouldBe(1);
    }

    [Test]
    public async Task AMessageThatCannotBeRead_IsTakenAsThePersonsMessage()
    {
        await StoreAsync(Question("first"), Reply("one"));
        await _repository.AddMessagesAsync(
            _chat,
            [new AIMessage { Role = "user", ContentJson = """{"role":"user","contents":[{"$type":"removedType"}]}""" }]);
        await StoreAsync(Reply("two"));

        (await _repository.DeleteMessagesAfterLastUserMessageAsync(_chat)).ShouldBe(1);
    }

    [Test]
    public async Task AChatWithNoMessageFromAPerson_IsLeftAlone()
    {
        await StoreAsync(Reply("hello"), AnswerFor("a"), Reply("done"));

        (await _repository.DeleteMessagesAfterLastUserMessageAsync(_chat)).ShouldBe(0);

        (await _repository.GetMessagesAsync(_chat)).Count.ShouldBe(3);
    }

    private static ChatMessage Question(string text)
        => new(ChatRole.User, text) { MessageId = Guid.NewGuid().ToString() };

    private static ChatMessage Reply(string text) => new(ChatRole.Assistant, text);

    private static ChatMessage Answer(ToolApprovalRequestContent request, bool approved)
        => new(ChatRole.User, [request.CreateResponse(approved)]);

    private static ChatMessage AnswerFor(string callId)
        => Answer(new ToolApprovalRequestContent($"ficc_{callId}", new FunctionCallContent(callId, "delete_content")), approved: true);

    private Task StoreAsync(params ChatMessage[] messages)
        => _repository.AddMessagesAsync(
            _chat,
            messages.Select(m => new AIMessage
            {
                Role = m.Role.Value,
                ContentJson = AIStoredMessageMapper.Serialize(m),
                ContentText = m.Text,
            }).ToList());

    private async Task<ToolApprovalRequestContent> OpenRequestAsync()
        => (await _provider.GetDanglingApprovalRequestsAsync(_chat)).ShouldHaveSingleItem();

    private async Task<List<string?>> StoredTextsAsync()
        => (await _repository.GetMessagesAsync(_chat)).Select(m => m.ContentText).ToList();

    private async Task<List<Type>> StoredApprovalsAsync()
        => (await _repository.GetMessagesAsync(_chat))
            .SelectMany(m => AIStoredMessageMapper.TryDeserialize(m.ContentJson)!.Contents)
            .Where(c => c is ToolApprovalRequestContent or ToolApprovalResponseContent)
            .Select(c => c.GetType())
            .ToList();

    private async Task RunAsync(params ChatMessage[] messages)
    {
        var tool = AIFunctionFactory.Create((string? id = null) => ++_toolRuns, "delete_content");
        var agent = new ChatClientAgent(
            new CallingModel(_callArguments),
            new ChatClientAgentOptions
            {
                ChatOptions = new ChatOptions { Tools = [new ApprovalRequiredAIFunction(tool)] },
                ChatHistoryProvider = _provider,
            });

        // The session is saved with the chat between requests, as the stream endpoint does.
        var session = await _provider.GetSessionStateAsync(_chat) is { } state
            ? await agent.DeserializeSessionAsync(state)
            : await agent.CreateSessionAsync();
        _provider.BindConversation(session, _chat);
        await agent.RunStreamingAsync(messages, session).ToAgentResponseAsync();
        await _provider.SaveSessionStateAsync(_chat, await agent.SerializeSessionAsync(session));
    }

    /// <summary>Calls the tool until it has a result for it, so a redone turn calls it again.</summary>
    private sealed class CallingModel(Dictionary<string, object?>? arguments) : IChatClient
    {
        public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            await Task.CompletedTask;
            yield return messages.Any(m => m.Contents.OfType<FunctionResultContent>().Any())
                ? new ChatResponseUpdate(ChatRole.Assistant, "Done.")
                : new ChatResponseUpdate(ChatRole.Assistant, [new FunctionCallContent(CallId, "delete_content", arguments)]);
        }

        public Task<ChatResponse> GetResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose()
        {
        }
    }
}
