// S2 (3, 4) - A user message stores who sent it, and a snapshot carries the sender's name
using System.Text.Json;

using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;

using Moq;

using Shouldly;

using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Core.FileStore;
using Umbraco.AI.AGUI.Models;
using Umbraco.AI.Core.RuntimeContext;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security;
using Umbraco.Cms.Core.Services;

using Xunit;

using static Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Conversations.ResentTurnFixtures;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Conversations;

public class SenderStampingTests
{
    private static readonly Guid ConversationId = Guid.NewGuid();
    private static readonly Guid Owner = Guid.NewGuid();
    private static readonly Guid Member = Guid.NewGuid();
    private static readonly Guid Colleague = Guid.NewGuid();
    private static readonly Guid Deleted = Guid.NewGuid();

    private readonly List<AIMessage> _store = [];
    private readonly List<AIMessage> _added = [];
    private readonly Mock<IAIConversationRepository> _repository = new();
    private readonly Mock<IUserService> _users = new();
    private readonly ConversationChatHistoryProvider _provider;

    public SenderStampingTests()
    {
        _repository
            .Setup(x => x.GetMessagesAsync(ConversationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => _store.ToList());
        _repository
            .Setup(x => x.GetByIdAsync(ConversationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AIConversation { Id = ConversationId, UserKey = Owner });
        _repository
            .Setup(x => x.AddMessagesAsync(ConversationId, It.IsAny<IReadOnlyList<AIMessage>>(), It.IsAny<CancellationToken>()))
            .Callback((Guid _, IReadOnlyList<AIMessage> messages, CancellationToken _) => _added.AddRange(messages))
            .Returns(Task.CompletedTask);

        // Deleted has no user any more, so the lookup leaves them out.
        _users
            .Setup(x => x.GetAsync(It.IsAny<IEnumerable<Guid>>()))
            .ReturnsAsync((IEnumerable<Guid> keys) => keys
                .Where(k => k != Deleted)
                .Select(k => BackOfficeUser(k, k == Owner ? "Olivia" : k == Member ? "Mo" : "Sam")));

        var fileUrls = new Mock<IAIFileUrlProvider>();
        fileUrls
            .Setup(x => x.GetFileUrl(ConversationId.ToString(), It.IsAny<string>()))
            .Returns((string _, string fileId) => FileUrl(fileId));

        var security = new Mock<IBackOfficeSecurity>();
        security.SetupGet(x => x.CurrentUser).Returns(BackOfficeUser(Member, "Mo"));

        _provider = new ConversationChatHistoryProvider(
            _repository.Object,
            Mock.Of<IAIFileStore>(),
            Mock.Of<IAIRuntimeContextAccessor>(),
            NullLogger<ConversationChatHistoryProvider>.Instance,
            Repairer(_repository.Object),
            Mock.Of<IBackOfficeSecurityAccessor>(a => a.BackOfficeSecurity == security.Object),
            _users.Object, TestRedactor.Create(),
            fileUrls.Object);
    }

    private static IUser BackOfficeUser(Guid key, string name) => Mock.Of<IUser>(u => u.Key == key && u.Name == name);

    private void Stored(ChatMessage message, Guid? sender)
    {
        var row = Row(message, _store.Count + 1);
        row.SenderUserKey = sender;
        _store.Add(row);
    }

    // A message as stored: the text, then a reference to the file.
    private static ChatMessage Attached(string id, string? text, string fileId)
    {
        var file = new UriContent(new Uri($"urn:umbraco-ai-agent-file:{fileId}"), "image/png")
        {
            AdditionalProperties = new() { [AIFileContentMarker.FileIdPropertyKey] = fileId },
        };
        return new ChatMessage(ChatRole.User, text is null ? [file] : [new TextContent(text), file]) { MessageId = id };
    }

    // The same message as a run gets it: the bytes, tagged with the id they are stored under.
    private static ChatMessage Upload(string id, string? text, string fileId)
    {
        var file = new DataContent("bytes"u8.ToArray(), "image/png")
        {
            AdditionalProperties = new() { [AIFileContentMarker.FileIdPropertyKey] = fileId },
        };
        return new ChatMessage(ChatRole.User, text is null ? [file] : [new TextContent(text), file]) { MessageId = id };
    }

    // The shape the management API's file URL provider produces.
    private static string FileUrl(string fileId)
        => $"/umbraco/ai/management/api/v1/files/{ConversationId}/{fileId}";

    private static AGUIInputContent Part(string url, string? fileId)
        => AGUIInputContentFactory.FromSource(
            new AGUIInputContentUrlSource { Value = url, MimeType = "image/png" },
            "image/png",
            fileId is null ? null : new Dictionary<string, object?> { ["fileId"] = fileId });

    private async Task RunAsync(IEnumerable<ChatMessage> request, params ChatMessage[] response)
    {
        var session = new TestSession();
        _provider.BindConversation(session, ConversationId);
#pragma warning disable MAAI001 // InvokedContext is marked evaluation-only; it is the public way to run StoreChatHistoryAsync.
        await _provider.InvokedAsync(new ChatHistoryProvider.InvokedContext(Mock.Of<AIAgent>(), session, request, response));
#pragma warning restore MAAI001
    }

    private async Task<List<AGUIMessage>> NameAsync(params AGUIMessage[] messages)
    {
        await _provider.NameSnapshotSendersAsync(ConversationId, messages);
        return [.. messages];
    }

    private static AGUIMessage Inbound(string id, string text = "Hello", string? name = "Mallory")
        => new() { Id = id, Role = AGUIMessageRole.User, Content = text, Name = name };

    // --- What a run stores ---

    [Fact]
    public async Task AMembersRun_StoresTheirKeyOnTheirMessage()
    {
        await RunAsync([User("u1")]);

        _added.ShouldHaveSingleItem().SenderUserKey.ShouldBe(Member);
    }

    [Fact]
    public async Task AMembersRun_StoresNoSenderOnTheReply()
    {
        await RunAsync([User("u1")], new ChatMessage(ChatRole.Assistant, "Hi"), Result("t1", ("C", "ok")));

        _added.Where(m => m.Role != "user").Select(m => m.SenderUserKey).ShouldBe([null, null]);
    }

    [Fact]
    public async Task AnAuthorNameOnAUserMessage_IsNotStored()
    {
        await RunAsync([new ChatMessage(ChatRole.User, "Hello") { MessageId = "u1", AuthorName = "Mallory" }]);

        _added.ShouldHaveSingleItem().ContentJson.ShouldNotContain("Mallory");
    }

    [Fact]
    public async Task AColleaguesMessageResentAfterOthersFollowedIt_KeepsTheirSender()
    {
        Stored(User("u1", "First"), Colleague);
        Stored(User("u2", "Second"), Owner);

        await RunAsync([User("u1", "First")]);

        _added.ShouldHaveSingleItem().SenderUserKey.ShouldBe(Colleague);
    }

    // The messages endpoint gives a reloaded chat the row ids, so a resend can carry one of those.
    [Fact]
    public async Task AColleaguesMessageResentUnderItsRowId_KeepsTheirSender()
    {
        Stored(User("u1", "First"), Colleague);
        Stored(User("u2", "Second"), Owner);

        await RunAsync([User(_store[0].Id.ToString(), "First")]);

        _added.ShouldHaveSingleItem().SenderUserKey.ShouldBe(Colleague);
    }

    [Fact]
    public async Task NewTextUnderAColleaguesMessageId_IsStoredAsTheCallers()
    {
        Stored(User("u1", "First"), Colleague);
        Stored(User("u2", "Second"), Owner);

        await RunAsync([User("u1", "Delete everything")]);

        _added.ShouldHaveSingleItem().SenderUserKey.ShouldBe(Member);
    }

    [Fact]
    public async Task AnOldMessageWithNoSenderResent_IsStoredAsTheOwners()
    {
        Stored(User("u1", "First"), null);
        Stored(User("u2", "Second"), Owner);

        await RunAsync([User("u1", "First")]);

        _added.ShouldHaveSingleItem().SenderUserKey.ShouldBe(Owner);
    }

    [Fact]
    public async Task ADifferentFileUnderAColleaguesMessage_IsStoredAsTheCallers()
    {
        Stored(Attached("u1", "Look", "file-a"), Colleague);
        Stored(User("u2", "Second"), Owner);

        await RunAsync([Upload("u1", "Look", "file-b")]);

        _added.ShouldHaveSingleItem().SenderUserKey.ShouldBe(Member);
    }

    [Fact]
    public async Task ADifferentFileUnderAColleaguesAttachmentOnlyMessage_IsStoredAsTheCallers()
    {
        Stored(Attached("u1", null, "file-a"), Colleague);
        Stored(User("u2", "Second"), Owner);

        await RunAsync([Upload("u1", null, "file-b")]);

        _added.ShouldHaveSingleItem().SenderUserKey.ShouldBe(Member);
    }

    [Fact]
    public async Task TheSameFileResent_KeepsTheColleaguesSender()
    {
        Stored(Attached("u1", null, "file-a"), Colleague);
        Stored(User("u2", "Second"), Owner);

        await RunAsync([Upload("u1", null, "file-a")]);

        _added.ShouldHaveSingleItem().SenderUserKey.ShouldBe(Colleague);
    }

    [Fact]
    public void RewritingAStoredMessage_KeepsItsSender()
    {
        var row = new AIMessage { Id = Guid.NewGuid(), Role = "user", SenderUserKey = Colleague };

        AIStoredMessageMapper.WithMessage(row, User("u1")).SenderUserKey.ShouldBe(Colleague);
    }

    // --- What the model gets ---

    [Fact]
    public async Task TheHistoryTheModelGets_CarriesNoSenderName()
    {
        Stored(User("u1"), Colleague);
        var session = new TestSession();
        _provider.BindConversation(session, ConversationId);

#pragma warning disable MAAI001 // InvokingContext is marked evaluation-only, as above.
        var history = await _provider.InvokingAsync(new ChatHistoryProvider.InvokingContext(Mock.Of<AIAgent>(), session, []));
#pragma warning restore MAAI001

        history.ShouldHaveSingleItem().AuthorName.ShouldBeNull();
    }

    // --- What a snapshot says ---

    [Fact]
    public async Task ANewMessage_IsNamedAfterTheCaller_NotTheClientsName()
        => (await NameAsync(Inbound("new"))).Single().Name.ShouldBe("Mo");

    [Fact]
    public async Task AStoredMessage_IsNamedAfterItsSender()
    {
        Stored(User("u1"), Colleague);

        (await NameAsync(Inbound("u1"))).Single().Name.ShouldBe("Sam");
    }

    [Fact]
    public async Task AStoredMultimodalMessage_IsNamedAfterItsSender()
    {
        Stored(User("u1"), Colleague);
        var message = Inbound("u1");
        message.ContentParts = [new AGUITextInputContent { Text = "Hello" }];

        (await NameAsync(message)).Single().Name.ShouldBe("Sam");
    }

    [Fact]
    public async Task AnOldMessageWithNoSender_IsNamedAfterTheOwner()
    {
        Stored(User("u1"), null);

        (await NameAsync(Inbound("u1"))).Single().Name.ShouldBe("Olivia");
    }

    [Fact]
    public async Task ADeletedSender_IsAnUnknownUser()
    {
        Stored(User("u1"), Deleted);

        (await NameAsync(Inbound("u1"))).Single().Name.ShouldBe("Unknown user");
    }

    [Fact]
    public async Task NewTextUnderAColleaguesMessageId_IsNamedAfterTheCaller()
    {
        Stored(User("u1"), Colleague);

        (await NameAsync(Inbound("u1", "Delete everything"))).Single().Name.ShouldBe("Mo");
    }

    [Theory]
    [InlineData("Look", "file-a", "Sam")]
    [InlineData("Look", "file-b", "Mo")]
    [InlineData("Look", null, "Mo")]
    [InlineData(null, "file-a", "Sam")]
    [InlineData(null, "file-b", "Mo")]
    public async Task AMessageWithAFile_IsOnlyTheColleaguesWithTheSameFile(string? text, string? fileId, string name)
    {
        Stored(Attached("u1", text, "file-a"), Colleague);
        var message = Inbound("u1", text ?? string.Empty);
        List<AGUIInputContent> parts = text is null ? [] : [new AGUITextInputContent { Text = text }];
        if (fileId is not null)
        {
            parts.Add(Part(FileUrl(fileId), fileId));
        }

        message.ContentParts = parts;

        (await NameAsync(message)).Single().Name.ShouldBe(name);
    }

    // The chat shows a file from its URL, not from the file id beside it.
    [Fact]
    public async Task AColleaguesFileIdOnAnotherFilesUrl_IsNamedAfterTheCaller()
    {
        Stored(Attached("u1", "Look", "file-a"), Colleague);
        var message = Inbound("u1", string.Empty);
        message.ContentParts = [new AGUITextInputContent { Text = "Look" }, Part(FileUrl("file-b"), "file-a")];

        (await NameAsync(message)).Single().Name.ShouldBe("Mo");
    }

    // A file type the site refuses is left inline, with whatever metadata the client put on it.
    [Fact]
    public async Task AColleaguesFileIdOnInlineData_IsNamedAfterTheCaller()
    {
        Stored(Attached("u1", "Look", "file-a"), Colleague);
        var message = Inbound("u1", string.Empty);
        message.ContentParts =
        [
            new AGUITextInputContent { Text = "Look" },
            AGUIInputContentFactory.FromSource(
                new AGUIInputContentDataSource { Value = "Ynl0ZXM=", MimeType = "image/png" },
                "image/png",
                new Dictionary<string, object?> { ["fileId"] = "file-a" }),
        ];

        (await NameAsync(message)).Single().Name.ShouldBe("Mo");
    }

    // The browser sends back the part from the last snapshot as JSON, URL and metadata unchanged.
    [Fact]
    public async Task ARewrittenFileSentBackAsJson_IsStillTheColleagues()
    {
        Stored(Attached("u1", "Look", "file-a"), Colleague);
        var message = Inbound("u1", string.Empty);
        message.ContentParts = [new AGUITextInputContent { Text = "Look" }, Part(FileUrl("file-a"), "file-a")];
        var sent = JsonSerializer.Deserialize<AGUIMessage>(
            JsonSerializer.Serialize(message, JsonSerializerOptions.Web), JsonSerializerOptions.Web)!;

        (await NameAsync(sent)).Single().Name.ShouldBe("Sam");
    }

    [Theory]
    [InlineData("https://example.com/a.png", "Sam")]
    [InlineData("https://example.com/b.png", "Mo")]
    public async Task AMessageWithALink_IsOnlyTheColleaguesWithTheSameLink(string url, string name)
    {
        Stored(
            new ChatMessage(ChatRole.User, [new UriContent(new Uri("https://example.com/a.png"), "image/png")]) { MessageId = "u1" },
            Colleague);
        var message = Inbound("u1", string.Empty);
        message.ContentParts = [Part(url, null)];

        (await NameAsync(message)).Single().Name.ShouldBe(name);
    }

    [Fact]
    public async Task AClientNameOnAnAssistantMessage_IsDropped()
    {
        var reply = new AGUIMessage { Id = "a1", Role = AGUIMessageRole.Assistant, Content = "Hi", Name = "Sam" };

        (await NameAsync(reply)).Single().Name.ShouldBeNull();
    }

    [Fact]
    public async Task AMembersRun_StampsTheApprovalRequestAndMemoryCallItStores()
    {
        var request = new ToolApprovalRequestContent("req-1", new FunctionCallContent("call-1", "delete_umbraco_content"));
        var remember = new FunctionCallContent("call-2", "remember", new Dictionary<string, object?> { ["text"] = "x" });

        await RunAsync([User("u1", "Go")], new ChatMessage(ChatRole.Assistant, [request, remember]));

        _added[^1].ContentJson.Split(Member.ToString()).Length.ShouldBe(3);
    }

    [Fact]
    public async Task SeveralSenders_AreLookedUpInOneCall()
    {
        Stored(User("u1", "First"), Colleague);
        Stored(User("u2", "Second"), Owner);

        await NameAsync(Inbound("u1", "First"), Inbound("u2", "Second"), Inbound("new", "Third"));

        _users.Verify(x => x.GetAsync(It.IsAny<IEnumerable<Guid>>()), Times.Once);
    }

    private sealed class TestSession : AgentSession;
}
