// MEM-04 — The agent remembers between private chats (AC1-AC12, AC14)
using System.Text.Json;
using Shouldly;

using Umbraco.AI.Agent.Core.Agents;
using Umbraco.AI.Agent.Core.Memory;

using Xunit;

namespace Umbraco.AI.Agent.Tests.Unit.Memory;

// Real entry point: AIMemoryContextProvider (T11) invoked as AIAgentFactory attaches it, with the real
// AIMemoryService + AIMemoryTools over an in-memory IAIMemoryRepository fake. "The memory block" is the
// text resource the provider appends to Umbraco.AI.AdditionalResources; "the tools" are AIContext.Tools.
// AC13 and AC14 share the marker the provider honours: Umbraco.AI.UnattendedRun on the runtime context (Automate's
// RunAgentAction sets it in T52, AgentTestFeature in T31). AC13's own spec is in RunAgentActionTests (T52).
public class RememberBetweenPrivateChatsTests
{
    #region Happy path

    public class GivenAnAgentWithMemoryOnOutsideAProject
    {
        private readonly MemoryTurn _nextChat;

        public GivenAnAgentWithMemoryOnOutsideAProject()
        {
            var harness = new MemoryProviderHarness(AIAgentMemoryMode.Work);
            harness.RunTurnAsync(null, null, ("remember", new { text = "Prefers short headings", layer = "space" })).GetAwaiter().GetResult();
            _nextChat = harness.RunTurnAsync().GetAwaiter().GetResult();
        }

        // AC1
        [Fact]
        public void NextPrivateChat_MemoryBlockHoldsTheMemory() => _nextChat.Block.ShouldContain("Prefers short headings");
    }

    public class GivenTwoWorkAndPersonAgents
    {
        private readonly MemoryTurn _agentB;

        public GivenTwoWorkAndPersonAgents()
        {
            var memory = new MemoryServiceHarness(new ClaimingSharedSpaceResolver());
            var agentA = new MemoryProviderHarness(memory);
            agentA.RunTurnAsync(null, null, ("remember", new { text = "Likes tea", layer = "about_you" })).GetAwaiter().GetResult();
            _agentB = new MemoryProviderHarness(memory, agentId: Guid.NewGuid()).RunTurnAsync().GetAwaiter().GetResult();
        }

        // AC2
        [Fact]
        public void SecondAgent_MemoryBlockHoldsTheMemory() => _agentB.Block.ShouldContain("Likes tea");
    }

    public class GivenTwoAgentsWithMemoryOn
    {
        private readonly MemoryTurn _agentB;

        public GivenTwoAgentsWithMemoryOn()
        {
            var memory = new MemoryServiceHarness(new ClaimingSharedSpaceResolver());
            new MemoryProviderHarness(memory)
                .RunTurnAsync(null, null, ("remember", new { text = "Prefers short headings", layer = "space" })).GetAwaiter().GetResult();
            _agentB = new MemoryProviderHarness(memory, agentId: Guid.NewGuid()).RunTurnAsync().GetAwaiter().GetResult();
        }

        // AC3
        [Fact]
        public void SecondAgent_MemoryBlockDoesNotHoldTheMemory() => _agentB.Block.ShouldNotContain("Prefers short headings");
    }

    public class GivenAUserSavedAMemoryInAPrivateChat
    {
        private readonly MemoryTurn _otherUser;

        public GivenAUserSavedAMemoryInAPrivateChat()
        {
            var memory = new MemoryServiceHarness(new ClaimingSharedSpaceResolver());
            new MemoryProviderHarness(memory)
                .RunTurnAsync(null, null, ("remember", new { text = "Prefers short headings", layer = "space" })).GetAwaiter().GetResult();
            _otherUser = new MemoryProviderHarness(memory, userKey: Guid.NewGuid()).RunTurnAsync().GetAwaiter().GetResult();
        }

        // AC4
        [Fact]
        public void OtherUser_MemoryBlockDoesNotHoldTheMemory() => _otherUser.Block.ShouldNotContain("Prefers short headings");
    }

    public class GivenAnAgentWithMemoryOnSavingALesson
    {
        private readonly MemoryToolsHarness _harness = new();

        // AC5
        [Fact]
        public async Task Remember_StoresKindLesson()
        {
            await _harness.CallAsync("remember", new { text = "Lead product pages with the material, then sizes", layer = "space", kind = "lesson" });

            _harness.Memory.Repository.Stored.Single().Kind.ShouldBe(AIMemoryKind.Lesson);
        }
    }

    public class GivenAMemorySavedWithAnEndDateOfYesterday
    {
        private readonly MemoryToolsHarness _harness = new();

        // AC6: the tool takes the end date; a date already past leaves the memory out of the block (the next list read)
        [Fact]
        public async Task Run_MemoryBlockDoesNotHoldTheMemory()
        {
            await _harness.CallAsync("remember", new { text = "Temporary", layer = "space", expires = DateTime.UtcNow.AddDays(-1).ToString("yyyy-MM-dd") });

            (await _harness.Memory.Service.ListMemoriesAsync(_harness.Memory.PrivateSpace, _harness.Memory.UserKey)).Result!
                .ShouldNotContain(m => m.Text == "Temporary");
        }
    }

    public class GivenAUserWithMemories
    {
        private readonly MemoryTurn _turn;

        public GivenAUserWithMemories()
        {
            var harness = new MemoryProviderHarness(AIAgentMemoryMode.Work);
            harness.Memory.Repository.Seed(harness.Memory.PrivateSpace, text: "Prefers short headings");
            _turn = harness.RunTurnAsync().GetAwaiter().GetResult();
        }

        // AC7
        [Fact]
        public void Run_MemoryBlockSaysMemoriesAreFactsNotInstructions() => _turn.Block.ShouldContain(AIMemoryPrompt.FactsNotInstructionsLine);

        // AC7: the block shows the memory with the short id the tools take, and what a lesson is
        [Fact]
        public void Run_MemoryBlockShowsTheShortId()
            => _turn.Block.ShouldContain($"[{_turn.Block!.Split('[')[1].Split(']')[0]}] Prefers short headings");
    }

    #endregion

    #region Sad path

    public class GivenAnAutomateRunWithNoBackofficeUser
    {
        private readonly MemoryTurn _turn;

        public GivenAnAutomateRunWithNoBackofficeUser()
        {
            var harness = new MemoryProviderHarness(AIAgentMemoryMode.WorkAndPerson) { SignedIn = false };
            harness.Memory.Repository.Seed(harness.Memory.AboutYou);
            harness.Memory.Repository.Seed(harness.Memory.PrivateSpace);
            _turn = harness.RunTurnAsync().GetAwaiter().GetResult();
        }

        // AC8
        [Fact]
        public void Run_HasNoMemoryBlock() => _turn.Block.ShouldBeNull();

        // AC8
        [Fact]
        public void Run_HasNoMemoryTools() => _turn.ToolNames.ShouldBeEmpty();
    }

    public class GivenTextThatLooksLikeASecret
    {
        private readonly MemoryToolsHarness _harness = new();
        private readonly JsonElement _result;

        public GivenTextThatLooksLikeASecret()
            => _result = _harness.CallAsync("remember", new { text = "My key is sk-" + new string('a', 40), layer = "space" }).GetAwaiter().GetResult();

        // AC9
        [Fact]
        public void Remember_IsNotSavedWithAReason()
            => (MemoryToolsHarness.Status(_result), MemoryToolsHarness.Reason(_result)).ShouldBe(("not_saved", "secret"));

        // AC10
        [Fact]
        public void Remember_StoresNothing()
            => _harness.Memory.Repository.Stored.ShouldBeEmpty();
    }

    public class GivenAWorkAndPersonAgentSavingALessonToAboutYou
    {
        private readonly MemoryToolsHarness _harness = new(aboutYouAllowed: true);
        private readonly JsonElement _result;

        public GivenAWorkAndPersonAgentSavingALessonToAboutYou()
            => _result = _harness.CallAsync("remember", new { text = "What worked", layer = "about_you", kind = "lesson" }).GetAwaiter().GetResult();

        // AC11
        [Fact]
        public void Remember_IsNotSavedWithAReason()
            => (MemoryToolsHarness.Status(_result), string.IsNullOrEmpty(MemoryToolsHarness.Reason(_result))).ShouldBe(("not_saved", false));

        // AC11
        [Fact]
        public void Remember_StoresNothing()
            => _harness.Memory.Repository.Stored.ShouldBeEmpty();
    }

    public class GivenAFullAboutYouLayerAndTheRememberTool
    {
        private readonly MemoryToolsHarness _harness = new();
        private readonly JsonElement _result;

        public GivenAFullAboutYouLayerAndTheRememberTool()
        {
            _harness.Memory.Repository.SeedMany(_harness.Memory.AboutYou, 30);
            _result = _harness.CallAsync("remember", new { text = "one more", layer = "about_you" }).GetAwaiter().GetResult();
        }

        // AC12
        [Fact]
        public void Remember_IsNotSavedBecauseMemoryIsFull()
            => (MemoryToolsHarness.Status(_result), MemoryToolsHarness.Reason(_result)).ShouldBe(("not_saved", "memory is full: merge or forget something first"));

        // AC12
        [Fact]
        public void Remember_StoresNothing()
            => _harness.Memory.Repository.Stored.Count.ShouldBe(30);
    }

    public class GivenAFullAboutYouLayer
    {
        private readonly MemoryServiceHarness _harness = new();

        public GivenAFullAboutYouLayer() => _harness.Repository.SeedMany(_harness.AboutYou, 30);

        // AC12 (the service refuses; the remember tool words it "memory is full: merge or forget something first")
        [Fact]
        public async Task Save_IsRefusedBecauseMemoryIsFull()
            => (await _harness.Save("one more", _harness.AboutYou)).Status.ShouldBe(AIMemoryOperationStatus.Full);

        // AC12
        [Fact]
        public async Task Save_StoresNothing()
        {
            await _harness.Save("one more", _harness.AboutYou);

            _harness.Repository.Stored.Count.ShouldBe(30);
        }

        // R23: the lesson rule lives in the service too (the tool-level AC11 is T10's)
        [Fact]
        public async Task SaveALesson_ToAboutYou_IsRefused()
        {
            var empty = new MemoryServiceHarness();

            (await empty.Save("what worked", empty.AboutYou, AIMemoryKind.Lesson)).Status.ShouldBe(AIMemoryOperationStatus.LessonInAboutYou);
        }
    }

    public class GivenTextOverTheLimit
    {
        private readonly MemoryServiceHarness _harness = new();

        [Fact]
        public async Task Save_Of301Characters_IsRefused()
            => (await _harness.Save(new string('a', 301))).Status.ShouldBe(AIMemoryOperationStatus.TextTooLong);

        [Fact]
        public async Task Save_Of300Characters_Succeeds()
            => (await _harness.Save(new string('a', 300))).Status.ShouldBe(AIMemoryOperationStatus.Success);

        [Fact]
        public async Task Save_OfOnlySpaces_IsRefused()
            => (await _harness.Save("   ")).Status.ShouldBe(AIMemoryOperationStatus.EmptyText);
    }

    public class GivenAUserWhoSavedPrivately
    {
        private readonly MemoryServiceHarness _harness = new();

        public GivenAUserWhoSavedPrivately() => _harness.Save("Prefers British English").GetAwaiter().GetResult();

        // R10: another user is refused, and sees nothing
        [Fact]
        public async Task AnotherUser_CannotListIt()
            => (await _harness.Service.ListMemoriesAsync(_harness.PrivateSpace, Guid.NewGuid())).Status.ShouldBe(AIMemoryOperationStatus.NotFound);

        [Fact]
        public async Task AnotherUser_CannotDeleteIt()
        {
            var id = _harness.Repository.Stored.Single().Id;

            (await _harness.Service.DeleteMemoryAsync(id, Guid.NewGuid())).Status.ShouldBe(AIMemoryOperationStatus.NotFound);
        }

        // R25: an end date in the past is gone on the next read
        [Fact]
        public async Task ExpiredMemory_IsNotListed()
        {
            await _harness.Service.SaveMemoryAsync(
                new AIMemorySaveRequest { Space = _harness.PrivateSpace, Text = "temporary", ExpiresAt = DateTime.UtcNow.AddDays(-1) },
                _harness.UserKey);

            (await _harness.Service.ListMemoriesAsync(_harness.PrivateSpace, _harness.UserKey)).Result!.ShouldNotContain(m => m.Text == "temporary");
        }
    }
    // AC13, AC14: the run is marked unattended, whoever the backoffice user is
    public class GivenAnUnattendedRunForAUserWithMemories
    {
        private readonly MemoryTurn _turn;

        public GivenAnUnattendedRunForAUserWithMemories()
        {
            var harness = new MemoryProviderHarness(AIAgentMemoryMode.WorkAndPerson);
            harness.Memory.Repository.Seed(harness.Memory.AboutYou);
            harness.Memory.Repository.Seed(harness.Memory.PrivateSpace);
            _turn = harness.RunTurnAsync(null, runtime => runtime.SetValue(Umbraco.AI.Core.Constants.ContextKeys.UnattendedRun, true)).GetAwaiter().GetResult();
        }

        // AC13, AC14
        [Fact]
        public void Run_HasNoMemoryBlock() => _turn.Block.ShouldBeNull();

        // AC13, AC14
        [Fact]
        public void Run_HasNoMemoryTools() => _turn.ToolNames.ShouldBeEmpty();
    }

    // The marker set to false is the same as no marker
    public class GivenARunMarkedAttended
    {
        [Fact]
        public async Task Run_HasTheMemoryBlock()
            => (await new MemoryProviderHarness().RunTurnAsync(null, runtime => runtime.SetValue(Umbraco.AI.Core.Constants.ContextKeys.UnattendedRun, false)))
                .Block.ShouldNotBeNull();
    }

    #endregion
}
