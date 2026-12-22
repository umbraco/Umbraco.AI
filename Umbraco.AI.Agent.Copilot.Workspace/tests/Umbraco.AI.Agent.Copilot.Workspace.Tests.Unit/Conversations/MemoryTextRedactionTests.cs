// R24 - Memory text is hidden by the reader's own rights: their own reads, the shared view and their runs
using System.Text.Json;

using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;

using Moq;

using Shouldly;

using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Core.FileStore;
using Umbraco.AI.Agent.Core.Memory;
using Umbraco.AI.Core.RuntimeContext;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security;
using Umbraco.Cms.Core.Services;

using Xunit;

using static Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Conversations.ResentTurnFixtures;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Conversations;

public class MemoryTextRedactionTests
{
    private const string AboutYou = "Anna is colour blind";
    private const string SharedText = "Releases go out on Tuesdays";

    private static readonly Guid ConversationId = Guid.NewGuid();
    private static readonly Guid Owner = Guid.NewGuid();
    private static readonly Guid Member = Guid.NewGuid();
    private static readonly Guid Viewer = Guid.NewGuid();

    private readonly Mock<IAIMemoryService> _memories = new();
    private readonly List<AIMessage> _rows = [];

    public MemoryTextRedactionTests()
        => _memories
            .Setup(x => x.GetMemoryAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Attempt<AIMemory?, AIMemoryOperationStatus>.Fail(AIMemoryOperationStatus.NotFound));

    private void Add(ChatMessage message, Guid? sender = null)
    {
        var row = Row(message, _rows.Count + 1);
        row.SenderUserKey = sender;
        _rows.Add(row);
    }

    private static ChatMessage Call(string tool, string? text = null, string id = "call-1")
        => new(ChatRole.Assistant,
        [
            new FunctionCallContent(id, tool, text is null
                ? new Dictionary<string, object?> { ["id"] = "abc" }
                : new Dictionary<string, object?> { ["text"] = text, ["layer"] = "about_you" }),
        ]);

    private static ChatMessage Result(object result, string id = "call-1")
        => new(ChatRole.Tool, [new FunctionResultContent(id, JsonSerializer.SerializeToElement(result))]);

    private static object Saved(string status, string text, string spaceType, Guid spaceKey)
        => new { status, memory = new { id = Guid.NewGuid(), text, spaceType, spaceKey } };

    // A save by Member's run, about Member.
    private void MembersAboutYouSave(string status = "saved")
    {
        Add(User("u1", "Remember this about me"), Member);
        Add(Call(AIMemoryTools.RememberName, AboutYou));
        Add(Result(Saved(status, AboutYou, "user", Member)));
    }

    private async Task<string> ReadByAsync(Guid viewer)
        => string.Join("\n", (await TestRedactor.Create(_memories.Object).RedactAsync(_rows, viewer, Owner)).Select(r => r.ContentJson));

    [Fact]
    public async Task AnAboutYouSave_IsShownToThePersonItIsAbout()
    {
        MembersAboutYouSave();

        (await ReadByAsync(Member)).ShouldContain(AboutYou);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AnAboutYouSave_IsHiddenFromEveryoneElse(bool asOwner)
    {
        MembersAboutYouSave();

        (await ReadByAsync(asOwner ? Owner : Viewer)).ShouldNotContain(AboutYou);
    }

    [Fact]
    public async Task AHiddenAboutYouSave_StillSaysSomethingWasRemembered()
    {
        MembersAboutYouSave();

        (await ReadByAsync(Owner)).ShouldContain("\"private\"");
    }

    [Fact]
    public async Task AForgottenAboutYouMemory_IsHiddenFromOthers()
    {
        Add(User("u1", "Forget that"), Member);
        Add(Call(AIMemoryTools.ForgetName));
        Add(Result(Saved("forgotten", AboutYou, "user", Member)));

        (await ReadByAsync(Owner)).ShouldNotContain(AboutYou);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AFailedSave_IsShownOnlyToThePersonWhoseRunMadeIt(bool own)
    {
        Add(User("u1", "Remember this"), Member);
        Add(Call(AIMemoryTools.RememberName, AboutYou));
        Add(Result(new { status = "not_saved", reason = AboutYou }));

        (await ReadByAsync(own ? Member : Owner)).Contains(AboutYou).ShouldBe(own);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ACallWithNoResult_IsShownOnlyToThePersonWhoseRunMadeIt(bool own)
    {
        Add(User("u1", "Remember this"), Member);
        Add(Call(AIMemoryTools.RememberName, AboutYou));

        (await ReadByAsync(own ? Member : Owner)).Contains(AboutYou).ShouldBe(own);
    }

    // The owner regenerated a member's turn: the run is the owner's, whatever the message above says.
    [Fact]
    public async Task ACallStampedWithItsRunSender_IsTheirsNotThePreviousMessageSenders()
    {
        Add(User("u1", "Remember this"), Member);
        var call = Call(AIMemoryTools.RememberName, AboutYou);
        call.Contents[0].AdditionalProperties = new() { ["umbraco.ai.runSender"] = Owner.ToString() };
        Add(call);

        (await ReadByAsync(Member)).ShouldNotContain(AboutYou);
    }

    [Fact]
    public async Task ASharedSpaceMemory_IsShownToAViewer()
    {
        Add(User("u1", "Remember this"), Member);
        Add(Call(AIMemoryTools.RememberName, SharedText));
        Add(Result(Saved("saved", SharedText, "project", Guid.NewGuid())));

        (await ReadByAsync(Viewer)).ShouldContain(SharedText);
    }

    [Fact]
    public async Task AnUnreadableRow_IsEmptiedForSomeoneElse()
    {
        Unreadable();

        (await ReadByAsync(Viewer)).ShouldNotContain(AboutYou);
    }

    [Theory]
    [InlineData("Text")]
    [InlineData("content")]
    public async Task AMalformedCallsText_IsHiddenToo(string key)
    {
        Add(User("u1", "Remember this"), Member);
        Add(new ChatMessage(ChatRole.Assistant,
            [new FunctionCallContent("call-1", AIMemoryTools.RememberName, new Dictionary<string, object?> { [key] = AboutYou })]));

        (await ReadByAsync(Owner)).ShouldNotContain(AboutYou);
    }

    [Fact]
    public async Task ARepeatedCallIdWithOtherText_IsTheLaterSendersOwnCall()
    {
        Add(User("u1", "Remember this"), Member);
        Add(Call(AIMemoryTools.RememberName, AboutYou));
        Add(User("u2", "And this"), Owner);
        Add(StampedCall(SharedText, "call-1", Owner));

        (await ReadByAsync(Owner)).ShouldContain(SharedText);
    }

    private void Unreadable() => _rows.Add(new AIMessage
    {
        Id = Guid.NewGuid(),
        Sequence = _rows.Count + 1,
        Role = "assistant",
        ContentJson = $"remember {AboutYou}",
    });

    [Fact]
    public async Task AnUnreadableRowInAChatOnlyItsOwnerWroteIn_StaysAsItIsForThem()
    {
        Add(User("u1", "Hello"));
        Unreadable();

        (await ReadByAsync(Owner)).ShouldContain(AboutYou);
    }

    [Fact]
    public async Task AnUnreadableRowInAChatSomeoneElseWroteIn_IsEmptiedForTheOwner()
    {
        Add(User("u1", "Hello"), Member);
        Unreadable();

        (await ReadByAsync(Owner)).ShouldNotContain(AboutYou);
    }

    private const string OtherResult = "page 42 deleted";

    private static ChatMessage OtherCall(string id, bool needsApproval = false)
    {
        var call = new FunctionCallContent(id, "delete_umbraco_content", new Dictionary<string, object?> { ["id"] = "42" });
        return new ChatMessage(ChatRole.Assistant, [needsApproval ? new ToolApprovalRequestContent("req-2", call) : call]);
    }

    // Some adapters repeat call ids, or send none at all.
    [Theory]
    [InlineData("call-1", false)]
    [InlineData("", false)]
    [InlineData("", true)]
    public async Task AnotherToolReusingAMemoryCallsId_KeepsItsResult(string id, bool needsApproval)
    {
        Add(User("u1", "Remember this"), Member);
        Add(Call(AIMemoryTools.RememberName, AboutYou, id));
        Add(Result(Saved("saved", AboutYou, "user", Member), id));
        Add(OtherCall(id, needsApproval));
        Add(Result(OtherResult, id));

        (await ReadByAsync(Owner)).ShouldContain(OtherResult);
    }

    [Fact]
    public async Task AnotherToolInTheSameReplyAsAMemoryCallWithItsId_KeepsItsResult()
    {
        Add(User("u1", "Remember this and delete 42"), Member);
        Add(Call(AIMemoryTools.RememberName, AboutYou, ""));
        Add(OtherCall(""));
        Add(Result(Saved("saved", AboutYou, "user", Member), ""));
        Add(Result(OtherResult, ""));

        (await ReadByAsync(Owner)).ShouldContain(OtherResult);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AMemoryCallSharingItsIdWithAnotherTool_StaysHidden(bool otherFirst)
    {
        Add(User("u1", "Remember this and delete 42"), Member);
        Add(otherFirst ? OtherCall("") : Call(AIMemoryTools.RememberName, AboutYou, ""));
        Add(otherFirst ? Call(AIMemoryTools.RememberName, AboutYou, "") : OtherCall(""));
        Add(Result(new { status = "not_saved", reason = AboutYou }, ""));

        (await ReadByAsync(Owner)).ShouldNotContain(AboutYou);
    }

    [Fact]
    public async Task ACopyOfAMemoryCallAfterAnotherToolUsedItsId_StaysHidden()
    {
        Add(User("u1", "Remember this"), Member);
        Add(Call(AIMemoryTools.RememberName, AboutYou, ""));
        Add(OtherCall(""));
        Add(User("u2", "What day is it?"), Owner);
        Add(Call(AIMemoryTools.RememberName, AboutYou, ""));

        (await ReadByAsync(Owner)).ShouldNotContain(AboutYou);
    }

    private void ForgetCallWith(string key, object value)
    {
        Add(User("u1", "Forget that"), Member);
        Add(new ChatMessage(ChatRole.Assistant,
            [new FunctionCallContent("call-1", AIMemoryTools.ForgetName, new Dictionary<string, object?> { [key] = value })]));
    }

    [Theory]
    [InlineData("id", false)]
    [InlineData("replaces", true)]
    public async Task ANotePutWhereAMemoryIdBelongs_IsHidden(string key, bool asList)
    {
        ForgetCallWith(key, asList ? new[] { "1a2b3c4d", AboutYou } : AboutYou);

        (await ReadByAsync(Owner)).ShouldNotContain(AboutYou);
    }

    [Theory]
    [InlineData("id", false)]
    [InlineData("replaces", true)]
    public async Task ARealShortMemoryId_IsShown(string key, bool asList)
    {
        ForgetCallWith(key, asList ? new[] { "1a2b3c4d", "5e6f7a8b9c" } : "1a2b3c4d");

        (await ReadByAsync(Owner)).ShouldContain("1a2b3c4d");
    }

    private const string OwnersNote = "Olivia works from Odense";

    // The member's private save, waiting for its result, then the owner's own save. No ids, as some adapters.
    private void MembersPendingThenOwnersSave(string spaceType)
    {
        Add(User("u1", "Remember this about me"), Member);
        Add(Call(AIMemoryTools.RememberName, AboutYou, ""));
        Add(User("u2", "And remember this"), Owner);
        Add(Call(AIMemoryTools.RememberName, OwnersNote, ""));
        Add(Result(Saved("saved", OwnersNote, spaceType, spaceType == "user" ? Owner : Guid.NewGuid()), ""));
    }

    [Theory]
    [InlineData("user", true)]
    [InlineData("project", true)]
    [InlineData("project", false)]
    public async Task ALaterSaveWithTheSameId_DoesNotOpenAnEarlierPrivateOne(string spaceType, bool asOwner)
    {
        MembersPendingThenOwnersSave(spaceType);

        (await ReadByAsync(asOwner ? Owner : Viewer)).ShouldNotContain(AboutYou);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ResultsStoredOutOfOrder_DoNotOpenThePrivateCall(bool asOwner)
    {
        Add(User("u1", "Remember both"), Member);
        Add(Call(AIMemoryTools.RememberName, AboutYou, ""));
        Add(Call(AIMemoryTools.RememberName, SharedText, ""));
        Add(Result(Saved("saved", SharedText, "project", Guid.NewGuid()), ""));
        Add(Result(Saved("saved", AboutYou, "user", Member), ""));

        (await ReadByAsync(asOwner ? Owner : Viewer)).ShouldNotContain(AboutYou);
    }

    // The mirror: the owner's own shared result must not stand for the member's failed one, or the reverse.
    [Fact]
    public async Task AFailedSaveSharingItsIdAcrossSenders_IsShownToNeither()
    {
        Add(User("u1", "Remember this about me"), Member);
        Add(Call(AIMemoryTools.RememberName, AboutYou, ""));
        Add(User("u2", "And remember this"), Owner);
        Add(Call(AIMemoryTools.RememberName, OwnersNote, ""));
        Add(Result(new { status = "not_saved", reason = $"'{AboutYou}' was refused" }, ""));

        (await ReadByAsync(Owner)).ShouldNotContain(AboutYou);
    }

    [Fact]
    public async Task APrivateChatsOwnerWithNoCallIds_SeesAllTheirOwnNotes()
    {
        foreach (var (note, spaceType) in new[] { (AboutYou, "user"), (OwnersNote, "user-agent"), (SharedText, "project") })
        {
            Add(User("u", "Remember"));
            Add(Call(AIMemoryTools.RememberName, note, ""));
            Add(Result(Saved("saved", note, spaceType, spaceType == "project" ? Guid.NewGuid() : Owner), ""));
        }

        Add(Call(AIMemoryTools.RememberName, "Never saved", ""));
        Add(Result(new { status = "not_saved", reason = "full" }, ""));

        (await TestRedactor.Create(_memories.Object).RedactAsync(_rows, Owner, Owner)).ShouldBeSameAs(_rows);
    }

    // Every order of two calls and their results (any of them missing): sharing an id never shows a reader a
    // note they couldn't see with ids of their own.
    [Theory]
    [InlineData("project", "user")]
    [InlineData("user", "user")]
    [InlineData("project", "project")]
    public async Task ASharedCallId_NeverShowsMoreThanUniqueIds(string ownersSpace, string membersSpace)
    {
        var projectKey = Guid.NewGuid();
        var memberId = "a";
        var ownerId = "b";
        var leaks = new List<string>();

        List<(ChatMessage Message, Guid? Sender)> Parts(string first, string second)
        {
            ChatMessage Stamped(string note, string id, Guid sender)
            {
                var call = Call(AIMemoryTools.RememberName, note, id);
                call.Contents[0].AdditionalProperties = new() { ["umbraco.ai.runSender"] = sender.ToString() };
                return call;
            }

            return
            [
                (Stamped(AboutYou, first, Member), null),
                (Stamped(OwnersNote, second, Owner), null),
                (Result(Saved("saved", AboutYou, membersSpace, membersSpace == "user" ? Member : projectKey), first), null),
                (Result(Saved("saved", OwnersNote, ownersSpace, ownersSpace == "user" ? Owner : projectKey), second), null),
            ];
        }

        static IEnumerable<IEnumerable<int>> Orders(IReadOnlyList<int> left)
            => left.SelectMany(i => Orders(left.Where(j => j != i).ToList()).Select(rest => rest.Prepend(i)))
                .Prepend([]);

        foreach (var order in Orders([0, 1, 2, 3]).Select(o => o.ToList()))
        {
            foreach (var viewer in new[] { Owner, Member, Viewer })
            {
                async Task<string> ReadAsync(List<(ChatMessage Message, Guid? Sender)> parts)
                {
                    _rows.Clear();
                    order.ForEach(i => Add(parts[i].Message, parts[i].Sender));
                    return await ReadByAsync(viewer);
                }

                // Parts are built per read: redaction changes the arguments of the messages it is given.
                var unique = await ReadAsync(Parts(memberId, ownerId));
                var shared = await ReadAsync(Parts("", ""));
                leaks.AddRange(new[] { AboutYou, OwnersNote }
                    .Where(note => Count(shared, note) > Count(unique, note))
                    .Select(note => $"{string.Join(",", order)} {(viewer == Owner ? "owner" : viewer == Member ? "member" : "viewer")} {note}"));
            }
        }

        leaks.ShouldBeEmpty();

        static int Count(string text, string note) => text.Split(note).Length - 1;
    }

    private static ChatMessage StampedCall(string note, string id, Guid sender, string tool = AIMemoryTools.RememberName)
    {
        var call = tool == AIMemoryTools.RememberName
            ? Call(tool, note, id)
            : new ChatMessage(ChatRole.Assistant,
                [new FunctionCallContent(id, tool, new Dictionary<string, object?> { ["id"] = "1a2b3c4d", ["reason"] = note })]);
        return Stamped(call, sender);
    }

    private static ChatMessage Stamped(ChatMessage message, Guid sender)
    {
        message.Contents[0].AdditionalProperties = new() { ["umbraco.ai.runSender"] = sender.ToString() };
        return message;
    }

    // Each content alone, by its own row marker, so a leak through a copy of the same words is seen too.
    private async Task<bool[]> ShownRowsAsync(Guid viewer, string note)
        => (await TestRedactor.Create(_memories.Object).RedactAsync(_rows, viewer, Owner))
            .Select(r => r.ContentJson.Contains(note.Trim(), StringComparison.Ordinal))
            .ToArray();

    // Two calls and two results, every combination of senders, words, spaces, outcomes and order, each content
    // stamped or not. Row by row, one shared id must show no reader more than ids of their own, and nobody may
    // see another person's call or a result that isn't theirs or shared.
    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public async Task TwoCallsAndResultsWithOneId_NeverShowMoreThanUniqueIds(bool sameSender, bool stamped)
    {
        string[] secondNotes = [AboutYou, AboutYou + " ", OwnersNote];
        string[] outcomes = ["user", "project", "held", "not_saved", "error", "none"];
        int[][] orders = [[0, 2, 1, 3], [0, 1, 2, 3], [0, 1, 3, 2], [2, 0, 1, 3], [0, 3, 1, 2]];
        var projectKey = Guid.NewGuid();
        var firstSender = Member;
        var secondSender = sameSender ? Member : Owner;
        var problems = new List<string>();
        var shownCount = 0;

        ChatMessage? ResultFor(string outcome, string note, Guid sender, string id)
        {
            var result = outcome switch
            {
                "user" => Result(Saved("saved", note.Trim(), "user", sender), id),
                "project" => Result(Saved("saved", note.Trim(), "project", projectKey), id),
                "held" => Result(Saved("held", note.Trim(), "project", projectKey), id),
                "not_saved" => Result(new { status = "not_saved", reason = note }, id),
                "error" => Result($"Error: {note}", id),
                _ => null,
            };
            return result is null || !stamped ? result : Stamped(result, sender);
        }

        foreach (var secondNote in secondNotes)
            foreach (var firstOutcome in outcomes)
                foreach (var secondOutcome in outcomes)
                    foreach (var order in orders)
                    {
                        void Arrange(string firstId, string secondId)
                        {
                            (ChatMessage? Message, Guid Sender, bool IsShared)[] parts =
                            [
                                (StampedCall(AboutYou, firstId, firstSender), firstSender, false),
                    (StampedCall(secondNote, secondId, secondSender), secondSender, false),
                    (ResultFor(firstOutcome, AboutYou, firstSender, firstId), firstSender, firstOutcome == "project"),
                    (ResultFor(secondOutcome, secondNote, secondSender, secondId), secondSender, secondOutcome == "project"),
                ];
                            _rows.Clear();
                            _parts.Clear();
                            foreach (var (message, sender, isShared) in order.Select(i => parts[i]).Where(p => p.Message is not null))
                            {
                                Add(User($"u{_rows.Count}", "Go on"), sender);
                                _parts.Add((_rows.Count, sender, isShared));
                                Add(message!);
                            }
                        }

                        foreach (var viewer in new[] { Owner, Member, Viewer })
                            foreach (var note in new[] { AboutYou, OwnersNote })
                            {
                                Arrange("a", "b");
                                var unique = await ShownRowsAsync(viewer, note);
                                Arrange("", "");
                                var shared = await ShownRowsAsync(viewer, note);
                                shownCount += shared.Count(s => s);

                                problems.AddRange(_parts
                                    .Where(p => shared[p.Row] && (!unique[p.Row] || (p.Sender != viewer && !p.IsShared)))
                                    .Select(p => $"{firstOutcome}/{secondOutcome} '{secondNote}' {string.Join(",", order)} row {p.Row} viewer {(viewer == Owner ? "owner" : viewer == Member ? "member" : "viewer")}"));
                            }
                    }

        problems.ShouldBeEmpty();
        shownCount.ShouldBeGreaterThan(0);
    }

    private readonly List<(int Row, Guid Sender, bool IsShared)> _parts = [];

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public async Task TwoSendersSavingTheSameWords_NeverSeeEachOthersCall(string ending)
    {
        Add(User("u1", "Remember this about me"), Member);
        Add(StampedCall(AboutYou + ending, "", Member));
        Add(User("u2", "Remember this about me"), Owner);
        Add(StampedCall(AboutYou, "", Owner));
        Add(Stamped(Result(Saved("saved", AboutYou, "user", Owner), ""), Owner));

        (await ShownRowsAsync(Owner, AboutYou)).ShouldBe([false, false, false, true, true]);
    }

    [Fact]
    public async Task TwoSendersForgettingOneSharedMemory_DoNotOpenANoteInTheOthersCall()
    {
        Add(User("u1", "Forget that"), Member);
        Add(StampedCall(AboutYou, "", Member, AIMemoryTools.ForgetName));
        Add(User("u2", "Forget that"), Owner);
        Add(StampedCall("", "", Owner, AIMemoryTools.ForgetName));
        Add(Stamped(Result(Saved("forgotten", SharedText, "project", Guid.NewGuid()), ""), Owner));

        (await ReadByAsync(Viewer)).ShouldNotContain(AboutYou);
    }

    // The owner saved their own note; a member's hidden note with the same words must not blank it, as the gap
    // would say so.
    [Fact]
    public async Task AnotherPersonsHiddenResult_DoesNotBlankTheReadersOwnCall()
    {
        Add(User("u1", "Remember this"), Member);
        Add(StampedCall(AboutYou, "", Member));
        Add(Stamped(Result(Saved("held", AboutYou, "project", Guid.NewGuid()), ""), Member));
        Add(User("u2", "Remember this"), Owner);
        Add(StampedCall(AboutYou, "", Owner));

        (await ShownRowsAsync(Owner, AboutYou)).ShouldBe([false, false, false, false, true]);
    }

    [Fact]
    public async Task AHeldNoteItsSenderCanNoLongerSee_IsBlankedInTheirCallOnly()
    {
        Add(User("u1", "Remember both"), Member);
        Add(StampedCall(SharedText, "", Member));
        Add(StampedCall(AboutYou, "", Member));
        Add(Stamped(Result(Saved("held", SharedText, "project", Guid.NewGuid()), ""), Member));

        var read = await ReadByAsync(Member);

        (read.Contains(SharedText), read.Contains(AboutYou)).ShouldBe((false, true));
    }

    [Fact]
    public async Task ACallWithNoKnownSender_IsShownToNobody()
    {
        Add(Call(AIMemoryTools.RememberName, AboutYou));

        (await ReadByAsync(Owner)).ShouldNotContain(AboutYou);
    }

    [Theory]
    [InlineData("layer")]
    [InlineData("kind")]
    [InlineData("expires")]
    public async Task ANotePutInAnotherArgument_IsHidden(string key)
    {
        ForgetCallWith(key, AboutYou);

        (await ReadByAsync(Owner)).ShouldNotContain(AboutYou);
    }

    // The words "remember" and "forget" are only in the call, so an unreadable result is not found by them.
    [Fact]
    public async Task AnUnreadableResult_IsEmptiedForSomeoneElse()
    {
        Add(User("u1", "Hi"), Member);
        Add(Call(AIMemoryTools.RememberName, "x"));
        _rows.Add(new AIMessage { Id = Guid.NewGuid(), Sequence = 3, Role = "tool", ContentJson = $"broken {AboutYou}" });

        (await ReadByAsync(Viewer)).ShouldNotContain(AboutYou);
    }

    // The owner regenerated a member's turn and the save failed: the result is the owner's.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ARunsMemoryResult_IsStoredAsItsSenders(bool own)
    {
        Add(User("u1", "Remember this"), Member);
        await StoreRunAsync(Owner,
            Call(AIMemoryTools.RememberName, "x", ""),
            Result(new { status = "not_saved", reason = AboutYou }, ""));

        (await ReadByAsync(own ? Owner : Member)).Contains(AboutYou).ShouldBe(own);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AnotherToolSharingAMemoryCallsIdInAStoredRun_KeepsItsResult(bool needsApproval)
    {
        Add(User("u1", "Hello"), Owner);
        Add(User("u2", "Remember this and delete 42"), Member);
        await StoreRunAsync(Member,
            Call(AIMemoryTools.RememberName, AboutYou, ""),
            OtherCall("", needsApproval),
            Result(Saved("saved", AboutYou, "user", Member), ""),
            Result(OtherResult, ""));

        var read = await ReadByAsync(Owner);

        (read.Contains(OtherResult), read.Contains(AboutYou)).ShouldBe((true, false));
    }

    [Fact]
    public async Task ARunWithNoKnownSender_ShowsItsNotesToNobody()
    {
        Add(User("u1", "Remember this"));
        await StoreRunAsync(null, Call(AIMemoryTools.RememberName, AboutYou));

        (await ReadByAsync(Owner)).ShouldNotContain(AboutYou);
    }

    private async Task StoreRunAsync(Guid? sender, params ChatMessage[] messages)
        => _rows.AddRange(await Provider(Owner).ToStoredMessagesAsync(ConversationId, [], messages, sender));

    [Fact]
    public async Task APrivateChatsOwner_ReadsTheirRowsUnchanged()
    {
        Add(User("u1", "Remember this about me"));
        Add(Call(AIMemoryTools.RememberName, AboutYou));
        Add(Result(Saved("saved", AboutYou, "user", Owner)));

        (await TestRedactor.Create(_memories.Object).RedactAsync(_rows, Owner, Owner)).ShouldBeSameAs(_rows);
    }

    // What the sender's model is given, from the same stored rows.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ARunsHistory_HidesWhatItsSenderMayNotSee(bool own)
    {
        MembersAboutYouSave();

        (await LoadForRunAsync(own ? Member : Owner)).Contains(AboutYou).ShouldBe(own);
    }

    [Fact]
    public async Task LoadingARunsHistory_LeavesTheStoredRowsAlone()
    {
        MembersAboutYouSave();

        await LoadForRunAsync(Owner);

        _rows[2].ContentJson.ShouldContain(AboutYou);
    }

    private ConversationChatHistoryProvider Provider(Guid sender)
    {
        var repository = new Mock<IAIConversationRepository>();
        repository.Setup(x => x.GetMessagesAsync(ConversationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => _rows.ToList());
        repository.Setup(x => x.GetByIdAsync(ConversationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AIConversation { Id = ConversationId, UserKey = Owner });
        var security = new Mock<IBackOfficeSecurity>();
        security.SetupGet(x => x.CurrentUser).Returns(Mock.Of<IUser>(u => u.Key == sender));
        return new ConversationChatHistoryProvider(
            repository.Object,
            Mock.Of<IAIFileStore>(),
            Mock.Of<IAIRuntimeContextAccessor>(),
            NullLogger<ConversationChatHistoryProvider>.Instance,
            Repairer(repository.Object),
            Mock.Of<IBackOfficeSecurityAccessor>(a => a.BackOfficeSecurity == security.Object),
            Mock.Of<IUserService>(),
            TestRedactor.Create(_memories.Object));
    }

    private async Task<string> LoadForRunAsync(Guid sender)
    {
        var provider = Provider(sender);
        var session = new TestSession();
        provider.BindConversation(session, ConversationId);
#pragma warning disable MAAI001 // InvokingContext is marked evaluation-only; it is the public way to run ProvideChatHistoryAsync.
        var history = await provider.InvokingAsync(new ChatHistoryProvider.InvokingContext(Mock.Of<AIAgent>(), session, []));
#pragma warning restore MAAI001
        return JsonSerializer.Serialize(history.ToList(), AIJsonUtilities.DefaultOptions);
    }

    private sealed class TestSession : AgentSession;
}
