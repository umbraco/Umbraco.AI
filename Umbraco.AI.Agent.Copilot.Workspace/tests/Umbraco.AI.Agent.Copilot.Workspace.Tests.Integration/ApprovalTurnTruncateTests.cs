using System.Runtime.CompilerServices;
using System.Text.Json;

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
using Umbraco.AI.Agent.Core.Memory;
using Umbraco.AI.Core.Contexts.ResourceTypes;
using Umbraco.AI.Core.EditableModels;
using Umbraco.AI.Core.RuntimeContext;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Persistence.EFCore.Scoping;
using Umbraco.Cms.Tests.Common.Testing;
using Umbraco.Cms.Tests.Integration.Testing;
using Umbraco.Extensions;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Integration;

/// <summary>
/// Redoing a turn that asked for approval, on the real store and SQLite: everything after the question goes,
/// the request and its answer included, so the tool runs only on a new approval.
/// </summary>
[TestFixture]
[UmbracoTest(Database = UmbracoTestOptions.Database.NewEmptyPerTest)]
internal sealed class ApprovalTurnTruncateTests : UmbracoIntegrationTest
{
    private const string CallId = "call-delete";

    private readonly Guid _owner = Guid.NewGuid();
    private readonly Guid _member = Guid.NewGuid();
    private readonly Dictionary<Guid, JsonElement> _sessions = [];

    private EFCoreAIConversationRepository _conversations = null!;
    private ConversationChatHistoryProvider _provider = null!;
    private Guid _signedIn;
    private Guid _chat;
    private int _toolRuns;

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
        _sessions.Clear();
        _conversations = new EFCoreAIConversationRepository(
            GetRequiredService<IEFCoreScopeProvider<UmbracoAIConversationsDbContext>>(),
            new AIConversationEntityFactory(Mock.Of<IAIEditableModelSerializer>(), new AIContextResourceTypeCollection(() => [])));

        var user = new Mock<IUser>();
        user.Setup(x => x.Key).Returns(() => _signedIn);
        var accessor = new Mock<IBackOfficeSecurityAccessor>();
        accessor.Setup(x => x.BackOfficeSecurity!.CurrentUser).Returns(user.Object);
        _provider = new ConversationChatHistoryProvider(
            _conversations,
            Mock.Of<IAIFileStore>(),
            Mock.Of<IAIRuntimeContextAccessor>(),
            NullLogger<ConversationChatHistoryProvider>.Instance,
            new AIRepeatedTurnRepairer(_conversations, NullLogger<AIRepeatedTurnRepairer>.Instance),
            accessor.Object,
            Mock.Of<IUserService>(),
            new AIMemoryTextRedactor(Mock.Of<IAIMemoryService>(), new AIMemorySpaceResolverCollection(() => [])));

        _chat = (await _conversations.CreateAsync(new AIConversation { UserKey = _owner, Title = "Chat" })).Id;
        // Only someone who can send to the chat can have a request waiting in it.
        var shares = new EFCoreAIConversationShareRepository(
            GetRequiredService<IEFCoreScopeProvider<UmbracoAIConversationsDbContext>>());
        await shares.SaveAsync(new AIConversationShare
        {
            ConversationId = _chat,
            SharedByUserKey = _owner,
            SharedWithUserKey = _member,
            ScopeMode = AIConversationShareScopeMode.Collaborative,
        });
    }

    [Test]
    public async Task RedoingAnApprovedTurn_RunsNothingWithoutANewApproval([Values] bool byTheOwner)
    {
        await RunAsync(_member, Question("u1", "delete 42"));
        await RunAsync(_member, Answer(await OpenRequestAsync(_member), approved: true));
        _toolRuns.ShouldBe(1);
        var redoer = byTheOwner ? _owner : _member;

        // A chat outside a project is only its owner's to truncate without a share.
        await _conversations.DeleteMessagesAfterLastUserMessageAsync(_chat, _owner);
        await RunAsync(redoer);

        _toolRuns.ShouldBe(1);
        (await ApprovalContentsAsync()).ShouldBe([nameof(ToolApprovalRequestContent)]);
    }

    [Test]
    public async Task RedoingATurnWhoseApprovalWasDenied_LeavesNeitherTheRequestNorTheAnswer()
    {
        await RunAsync(_member, Question("u1", "delete 42"));
        var request = await OpenRequestAsync(_member);
        // Someone else's run with no answer of its own denies what is left open.
        await RunAsync(_owner, Answer(request, approved: false));

        (await _conversations.GetLastUserMessageSenderAsync(_chat)).ShouldBe(_member);
        (await _conversations.GetLastUserMessageTextAsync(_chat)).ShouldBe("delete 42");
        await _conversations.DeleteMessagesAfterLastUserMessageAsync(_chat, _owner);

        (await _conversations.GetMessagesAsync(_chat)).Select(m => m.ContentText).ShouldBe(["delete 42"]);
        _toolRuns.ShouldBe(0);
    }

    [Test]
    public async Task AMessageWithOnlyAnAttachment_IsWhereTheTurnIsRedoneFrom()
    {
        var attachment = new ChatMessage(ChatRole.User, [new DataContent(new byte[] { 1 }, "image/png")]);
        await _conversations.AddMessagesAsync(
            _chat,
            new[] { Question("u1", "first"), new ChatMessage(ChatRole.Assistant, "one"), attachment, new ChatMessage(ChatRole.Assistant, "two") }
                .Select(m => new AIMessage
                {
                    Role = m.Role.Value,
                    SenderUserKey = m.Role == ChatRole.User ? _member : null,
                    ContentJson = AIStoredMessageMapper.Serialize(m),
                    ContentText = m.Text,
                })
                .ToList());

        (await _conversations.DeleteMessagesAfterLastUserMessageAsync(_chat, _owner)).ShouldBe(1);
    }

    private static ChatMessage Question(string id, string text) => new(ChatRole.User, text) { MessageId = id };

    private static ChatMessage Answer(ToolApprovalRequestContent request, bool approved)
        => new(ChatRole.User, [request.CreateResponse(approved)]);

    private async Task<ToolApprovalRequestContent> OpenRequestAsync(Guid sender)
    {
        _signedIn = sender;
        return (await _provider.GetApprovalToolCallsAsync(_chat, [CallId])).Values.Single();
    }

    private async Task<List<string>> ApprovalContentsAsync()
        => (await _conversations.GetMessagesAsync(_chat))
            .SelectMany(m => AIStoredMessageMapper.TryDeserialize(m.ContentJson)!.Contents)
            .Where(c => c is ToolApprovalRequestContent or ToolApprovalResponseContent)
            .Select(c => c.GetType().Name)
            .ToList();

    private async Task RunAsync(Guid sender, params ChatMessage[] messages)
    {
        _signedIn = sender;
        var tools = new ChatOptions
        {
            Tools = [new ApprovalRequiredAIFunction(AIFunctionFactory.Create(() => ++_toolRuns, "delete_content"))],
        };
        var agent = new ChatClientAgent(
            new CallingModel(),
            new ChatClientAgentOptions { ChatOptions = tools, ChatHistoryProvider = _provider });
        // Each sender's session state is kept between their runs, as the store keeps it.
        var session = _sessions.TryGetValue(sender, out var state)
            ? await agent.DeserializeSessionAsync(state)
            : await agent.CreateSessionAsync();
        _provider.BindConversation(session, _chat);
        await agent.RunStreamingAsync(messages, session).ToAgentResponseAsync();
        _sessions[sender] = await agent.SerializeSessionAsync(session);
    }

    // Asks for the tool until it has been answered, so a redone turn asks again.
    private sealed class CallingModel : IChatClient
    {
        public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            await Task.CompletedTask;
            yield return messages.Any(m => m.Contents.OfType<FunctionResultContent>().Any())
                ? new ChatResponseUpdate(ChatRole.Assistant, "Done.")
                : new ChatResponseUpdate(ChatRole.Assistant, [new FunctionCallContent(CallId, "delete_content")]);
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
