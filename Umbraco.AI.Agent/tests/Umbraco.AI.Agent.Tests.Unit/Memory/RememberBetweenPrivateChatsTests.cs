// MEM-04 — The agent remembers between private chats (AC1-AC12, AC14)
using Shouldly;

using Umbraco.AI.Agent.Core.Memory;

using Xunit;

namespace Umbraco.AI.Agent.Tests.Unit.Memory;

// Real entry point: AIMemoryContextProvider (T11) invoked as AIAgentFactory attaches it, with the real
// AIMemoryService + AIMemoryTools over an in-memory IAIMemoryRepository fake. "The memory block" is the
// text resource the provider appends to Umbraco.AI.AdditionalResources; "the tools" are AIContext.Tools.
//
// Pending specs: each body is the intended arrange/act/assert as comments, so this file compiles
// before the types exist. The builder replaces the comments with code and removes the Skip.
public class RememberBetweenPrivateChatsTests
{
    #region Happy path

    public class GivenAnAgentWithMemoryOnOutsideAProject
    {
        public GivenAnAgentWithMemoryOnOutsideAProject()
        {
            // Agent MemoryMode = Work; signed-in user; no project; run 1 calls remember
            // { text, layer: "space" }.
        }

        // AC1
        [Fact(Skip = "Pending")]
        public void NextPrivateChat_MemoryBlockHoldsTheMemory()
        {
            // When: the user starts a new chat with the same agent
            // Then: memoryBlock.ShouldContain(text);
        }
    }

    public class GivenTwoWorkAndPersonAgents
    {
        public GivenTwoWorkAndPersonAgents()
        {
            // Agents A and B MemoryMode = WorkAndPerson; A's run calls remember with layer: "about_you".
        }

        // AC2
        [Fact(Skip = "Pending")]
        public void SecondAgent_MemoryBlockHoldsTheMemory()
        {
            // When: the user chats with agent B
            // Then: memoryBlockForB.ShouldContain(text);
        }
    }

    public class GivenTwoAgentsWithMemoryOn
    {
        public GivenTwoAgentsWithMemoryOn()
        {
            // Agents A and B with memory on; A's private chat saves to layer: "space".
        }

        // AC3
        [Fact(Skip = "Pending")]
        public void SecondAgent_MemoryBlockDoesNotHoldTheMemory()
        {
            // When: the user chats with agent B
            // Then: memoryBlockForB.ShouldNotContain(text);
        }
    }

    public class GivenAUserSavedAMemoryInAPrivateChat
    {
        public GivenAUserSavedAMemoryInAPrivateChat()
        {
            // User 1 saves a space memory with agent A.
        }

        // AC4
        [Fact(Skip = "Pending")]
        public void OtherUser_MemoryBlockDoesNotHoldTheMemory()
        {
            // When: user 2 chats with agent A
            // Then: memoryBlockForUser2.ShouldNotContain(text);
        }
    }

    public class GivenAnAgentWithMemoryOnSavingALesson
    {
        public GivenAnAgentWithMemoryOnSavingALesson()
        {
            // Agent with memory on.
        }

        // AC5
        [Fact(Skip = "Pending")]
        public void Remember_StoresKindLesson()
        {
            // When: remember { kind: "lesson", layer: "space" }
            // Then: repository.Stored.Single().Kind.ShouldBe(AIMemoryKind.Lesson);
        }
    }

    public class GivenAMemorySavedWithAnEndDateOfYesterday
    {
        public GivenAMemorySavedWithAnEndDateOfYesterday()
        {
            // Stored memory with ExpiresAt = yesterday.
        }

        // AC6
        [Fact(Skip = "Pending")]
        public void Run_MemoryBlockDoesNotHoldTheMemory()
        {
            // When: the user chats with the agent
            // Then: memoryBlock.ShouldNotContain(expired.Text);
        }
    }

    public class GivenAUserWithMemories
    {
        public GivenAUserWithMemories()
        {
            // Agent with memory on; user has one memory.
        }

        // AC7
        [Fact(Skip = "Pending")]
        public void Run_MemoryBlockSaysMemoriesAreFactsNotInstructions()
        {
            // When: the user chats with the agent
            // Then: memoryBlock.ShouldContain(AIMemoryPrompt.FactsNotInstructionsLine);
        }
    }

    #endregion

    #region Sad path

    public class GivenAnAutomateRunWithNoBackofficeUser
    {
        public GivenAnAutomateRunWithNoBackofficeUser()
        {
            // Agent with memory on; no backoffice user on the runtime context.
        }

        // AC8
        [Fact(Skip = "Pending")]
        public void Run_HasNoMemoryBlock()
        {
            // When: the run starts
            // Then: memoryBlock.ShouldBeNull();
        }

        // AC8
        [Fact(Skip = "Pending")]
        public void Run_HasNoMemoryTools()
        {
            // When: the run starts
            // Then: (aiContext?.Tools ?? []).ShouldBeEmpty();
        }
    }

    public class GivenTextThatLooksLikeASecret
    {
        // Checked at the save-check seam (T6): the tool-level result and the empty repository are
        // checked once AIMemoryTools exists (T10).
        private readonly AIMemorySaveCheckResult _result;

        public GivenTextThatLooksLikeASecret()
        {
            var checks = MemorySaveCheckTestHelpers.Collection(new AIMemoryRulesCheck());
            var context = MemorySaveCheckTestHelpers.Context("My key is sk-" + new string('a', 40));
            _result = checks.CheckSaveAsync(context).GetAwaiter().GetResult();
        }

        // AC9
        [Fact]
        public void Remember_IsNotSaved()
        {
            _result.Outcome.ShouldBe(AIMemorySaveCheckOutcome.NotSaved);
        }

        // AC10
        [Fact]
        public void Remember_StoresNothing()
        {
            // A not saved answer is what stops the tool from writing a row.
            _result.Outcome.ShouldNotBe(AIMemorySaveCheckOutcome.Saved);
        }
    }

    public class GivenAWorkAndPersonAgentSavingALessonToAboutYou
    {
        public GivenAWorkAndPersonAgentSavingALessonToAboutYou()
        {
            // Agent MemoryMode = WorkAndPerson.
        }

        // AC11
        [Fact(Skip = "Pending")]
        public void Remember_IsNotSavedWithAReason()
        {
            // When: remember { kind: "lesson", layer: "about_you" }
            // Then: (result.Status, string.IsNullOrEmpty(result.Reason)).ShouldBe(("not_saved", false));
        }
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
    public class GivenAnAgentTestRunForAUserWithMemories
    {
        public GivenAnAgentTestRunForAUserWithMemories()
        {
            // Agent with memory on; user has memories; AgentTestFeature runs the agent so the runtime context carries ContextKeys.UnattendedRun.
        }

        // AC14
        [Fact(Skip = "Pending")]
        public void TestRun_HasNoMemoryBlock()
        {
            // When: the user runs an agent test
            // Then: memoryBlock.ShouldBeNull();
        }

        // AC14
        [Fact(Skip = "Pending")]
        public void TestRun_HasNoMemoryTools()
        {
            // When: the user runs an agent test
            // Then: (aiContext?.Tools ?? []).ShouldBeEmpty();
        }
    }

    #endregion
}
