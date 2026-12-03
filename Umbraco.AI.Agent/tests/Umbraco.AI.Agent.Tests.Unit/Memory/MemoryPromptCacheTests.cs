// MEM-08 — Memory keeps the prompt cache warm (AC1-AC12)
using System.Reflection;

using Shouldly;

using Umbraco.AI.Agent.Core.Agents;
using Umbraco.AI.Agent.Core.Memory;
using Umbraco.AI.Core.Tools;

using Xunit;

namespace Umbraco.AI.Agent.Tests.Unit.Memory;

// Real entry point: AIMemoryContextProvider attached to a real ChatClientAgent as AIAgentFactory will attach it
// (T12), with the real AIMemoryService + AIMemoryTools over an in-memory IAIMemoryRepository fake
// (MemoryProviderHarness). "The memory block" is the text resource the provider appends to
// Umbraco.AI.AdditionalResources; "the tools" are AIContext.Tools. Workspace turns reuse one AgentSession
// (saved and restored between turns); the sidebar keeps none. "Trailing note" is what the provider appends to
// PendingSystemMessage. AC1's final placement (after the AI Context, before the history) is the existing
// pipeline's: the system-message client puts instructions first and the volatile tail last, and the context
// injector adds AdditionalResources after the AI Context; T12's live acceptance reads the real order.
public class MemoryPromptCacheTests
{
    private const string ChangeNote = "changed since this chat started";

    #region Happy path

    public class GivenAnAgentWithInstructionsAContextAndMemories
    {
        private readonly MemoryTurn _turn;

        public GivenAnAgentWithInstructionsAContextAndMemories()
        {
            var harness = new MemoryProviderHarness();
            harness.Memory.Repository.Seed(harness.Memory.PrivateSpace, text: "Uses British spelling");
            _turn = harness.RunTurnAsync(null, runtime =>
            {
                // A resource the agent's own context already supplied (the project's, on Workspace).
                runtime.SetValue(
                    Umbraco.AI.Core.Constants.ContextKeys.AdditionalResources,
                    new List<Umbraco.AI.Core.Contexts.Resolvers.AIContextResolverResource>
                    {
                        new()
                        {
                            Id = Guid.NewGuid(),
                            ResourceTypeId = "text",
                            Name = "Project",
                            ContextName = "Project",
                            InjectionMode = Umbraco.AI.Core.Contexts.AIContextResourceInjectionMode.Always
                        }
                    });
            }).GetAwaiter().GetResult();
        }

        // AC1: the block joins the resources after what was already there, which the injector puts after the AI Context
        [Fact]
        public void MemoryBlock_IsTheLastResource()
            => _turn.Resources.Last().Id.ShouldBe(AIMemoryPrompt.BlockResourceId);

        // AC1: the block is a resource, not part of the agent's instructions or the message list
        [Fact]
        public void MemoryBlock_IsAnAlwaysInjectedResource()
            => _turn.Resources.Last().InjectionMode.ShouldBe(Umbraco.AI.Core.Contexts.AIContextResourceInjectionMode.Always);

        [Fact]
        public void Run_KeepsTheResourceItFound() => _turn.Resources.Count.ShouldBe(2);
    }

    public class GivenAWorkspaceChatWithASaveDuringTurnOne
    {
        private readonly MemoryTurn _turnOne;
        private readonly MemoryTurn _turnTwo;

        public GivenAWorkspaceChatWithASaveDuringTurnOne()
        {
            var harness = new MemoryProviderHarness();
            harness.Memory.Repository.Seed(harness.Memory.PrivateSpace, text: "Uses British spelling");
            _turnOne = harness.RunTurnAsync(null, null, ("remember", new { text = "Prefers short headings", layer = "space" })).GetAwaiter().GetResult();
            _turnTwo = harness.RunTurnAsync(_turnOne.Session).GetAwaiter().GetResult();
        }

        // AC2
        [Fact]
        public void TurnTwo_MemoryBlockIsByteIdenticalToTurnOne() => _turnTwo.Block.ShouldBe(_turnOne.Block);

        // AC3
        [Fact]
        public void TurnTwo_TrailingNoteHoldsTheNewMemory()
        {
            _turnTwo.PendingSystemMessage.ShouldContain(ChangeNote);
            _turnTwo.PendingSystemMessage.ShouldContain("Prefers short headings");
        }

        // AC3: the new memory stays out of the cached block
        [Fact]
        public void TurnTwo_MemoryBlockDoesNotHoldTheNewMemory() => _turnTwo.Block.ShouldNotContain("Prefers short headings");

        // AC3: the model can still forget what the note showed
        [Fact]
        public async Task TurnThree_TheNoteStillShowsTheMemoryUntilTheBlockIsBuiltAgain()
        {
            var harness = new MemoryProviderHarness();
            var one = await harness.RunTurnAsync(null, null, ("remember", new { text = "Prefers short headings", layer = "space" }));
            var two = await harness.RunTurnAsync(one.Session);
            var three = await harness.RunTurnAsync(two.Session);

            three.PendingSystemMessage.ShouldContain("Prefers short headings");
        }
    }

    public class GivenAWorkspaceChatWithAForgetDuringTurnOne
    {
        private readonly MemoryTurn _turnOne;
        private readonly MemoryTurn _turnTwo;
        private readonly AIMemory _forgotten;

        public GivenAWorkspaceChatWithAForgetDuringTurnOne()
        {
            var harness = new MemoryProviderHarness();
            _forgotten = harness.Memory.Repository.Seed(harness.Memory.PrivateSpace, text: "Dislikes semicolons");
            harness.Memory.Repository.Seed(harness.Memory.PrivateSpace, text: "Uses British spelling");
            var first = harness.RunTurnAsync().GetAwaiter().GetResult();
            var shortId = first.Block!.Split('\n').Single(l => l.Contains(_forgotten.Text)).Split('[', ']')[1];

            _turnOne = harness.RunTurnAsync(first.Session, null, ("forget", new { id = shortId })).GetAwaiter().GetResult();
            _turnTwo = harness.RunTurnAsync(_turnOne.Session).GetAwaiter().GetResult();
        }

        // AC4: the note says a memory was removed, never what it said
        [Fact]
        public void TurnTwo_TrailingNoteSaysItWasRemoved() => _turnTwo.PendingSystemMessage.ShouldContain("removed: 1 memory");

        // AC4, R16a: the removed text leaves the prompt, so the note doesn't repeat it
        [Fact]
        public void TurnTwo_TrailingNoteDoesNotHoldTheRemovedText() => _turnTwo.PendingSystemMessage.ShouldNotContain(_forgotten.Text);

        // AC4 (R16a): a forgotten memory leaves the block at once
        [Fact]
        public void TurnTwo_MemoryBlockDoesNotHoldIt() => _turnTwo.Block.ShouldNotContain(_forgotten.Text);

        [Fact]
        public void TurnTwo_MemoryBlockKeepsTheOtherMemory() => _turnTwo.Block.ShouldContain("Uses British spelling");
    }

    public class GivenASidebarChatWithASaveDuringTurnOne
    {
        private readonly MemoryTurn _turnTwo;

        public GivenASidebarChatWithASaveDuringTurnOne()
        {
            var harness = new MemoryProviderHarness();
            harness.RunTurnAsync(null, null, ("remember", new { text = "Prefers short headings", layer = "space" })).GetAwaiter().GetResult();
            _turnTwo = harness.RunTurnAsync().GetAwaiter().GetResult();
        }

        // AC6
        [Fact]
        public void TurnTwo_MemoryBlockHoldsTheNewMemory() => _turnTwo.Block.ShouldContain("Prefers short headings");

        // AC6: nothing is "new" in a block that was built this turn
        [Fact]
        public void TurnTwo_HasNoChangeNote() => (_turnTwo.PendingSystemMessage ?? string.Empty).ShouldNotContain(ChangeNote);
    }

    public class GivenAWorkspaceChatOnItsThirdTurnWithNothingChanged
    {
        private readonly MemoryTurn _turnOne;
        private readonly MemoryTurn _turnThree;

        public GivenAWorkspaceChatOnItsThirdTurnWithNothingChanged()
        {
            var harness = new MemoryProviderHarness();
            var memory = harness.Memory.Repository.Seed(harness.Memory.PrivateSpace, text: "Uses British spelling");
            _turnOne = harness.RunTurnAsync().GetAwaiter().GetResult();
            var two = harness.RunTurnAsync(_turnOne.Session).GetAwaiter().GetResult();

            // The block is frozen: a stored memory edited outside the chat reaches the note, never the block. A block
            // built again on turn three would show the new text, so this is how "not rebuilt" shows.
            harness.Memory.Service.UpdateMemoryAsync(memory.Id, "Uses American spelling", null, harness.Memory.UserKey).GetAwaiter().GetResult();
            _turnThree = harness.RunTurnAsync(two.Session).GetAwaiter().GetResult();
        }

        // AC12
        [Fact]
        public void TurnThree_DoesNotRebuildTheBlock() => _turnThree.Block.ShouldBe(_turnOne.Block);

        // AC12
        [Fact]
        public void TurnThree_ShowsTheEditInTheNote() => _turnThree.PendingSystemMessage.ShouldContain("updated");
    }

    #endregion

    #region Sad path

    public class GivenAWorkspaceChatWithNoChangeSinceTurnOne
    {
        private readonly MemoryTurn _turnTwo;

        public GivenAWorkspaceChatWithNoChangeSinceTurnOne()
        {
            var harness = new MemoryProviderHarness();
            harness.Memory.Repository.Seed(harness.Memory.PrivateSpace, text: "Uses British spelling");
            var one = harness.RunTurnAsync().GetAwaiter().GetResult();
            _turnTwo = harness.RunTurnAsync(one.Session).GetAwaiter().GetResult();
        }

        // AC5
        [Fact]
        public void TurnTwo_TrailingMessageHasNoMemoryNote()
            => (_turnTwo.PendingSystemMessage ?? string.Empty).ShouldNotContain(ChangeNote);
    }

    public class GivenAnAgentWithMemoryOn
    {
        // AC7: no [AITool] class in the Agent package is called remember or forget, so the picker can't list them
        [Fact]
        public void ToolPicker_DoesNotListRememberOrForget()
        {
            var toolIds = typeof(AIMemoryTools).Assembly.GetTypes()
                .Select(t => t.GetCustomAttribute<AIToolAttribute>())
                .OfType<AIToolAttribute>()
                .Select(a => a.Id);

            toolIds.Intersect([AIMemoryTools.RememberName, AIMemoryTools.ForgetName], StringComparer.OrdinalIgnoreCase).ShouldBeEmpty();
        }

        // AC7: the provider offers them to the run instead
        [Fact]
        public async Task Run_OffersThemThroughTheProvider()
            => (await new MemoryProviderHarness(AIAgentMemoryMode.Work).RunTurnAsync()).ToolNames
                .ShouldBe([AIMemoryTools.RememberName, AIMemoryTools.ForgetName], ignoreOrder: true);
    }

    public class GivenAPrivateWorkspaceChatWhoseBlockHoldsAUserAgentMemory
    {
        private readonly MemoryTurn _nextTurn;

        public GivenAPrivateWorkspaceChatWhoseBlockHoldsAUserAgentMemory()
        {
            var harness = new MemoryProviderHarness();
            var memory = harness.Memory.Repository.Seed(harness.Memory.PrivateSpace, text: "Uses British spelling");
            var one = harness.RunTurnAsync().GetAwaiter().GetResult();
            one.Block.ShouldContain(memory.Text);

            // The chat is shared: its space is now the shared chat's.
            _nextTurn = harness.RunTurnAsync(
                one.Session,
                runtime => runtime.SetValue(ClaimingSharedSpaceResolver.SpaceKeyProperty, Guid.NewGuid())).GetAwaiter().GetResult();
        }

        // AC8
        [Fact]
        public void AfterTheChatIsShared_BlockDoesNotHoldIt() => _nextTurn.Block.ShouldNotContain("Uses British spelling");

        // AC8: a block built again is a fresh start, not a change
        [Fact]
        public void AfterTheChatIsShared_HasNoChangeNote() => (_nextTurn.PendingSystemMessage ?? string.Empty).ShouldNotContain(ChangeNote);
    }

    public class GivenAWorkspaceChatWhoseBlockHoldsAnAboutYouMemory
    {
        private readonly MemoryProviderHarness _harness = new();
        private readonly MemoryTurn _turnOne;

        public GivenAWorkspaceChatWhoseBlockHoldsAnAboutYouMemory()
        {
            _harness.Memory.Repository.Seed(_harness.Memory.AboutYou, text: "Likes tea");
            _turnOne = _harness.RunTurnAsync().GetAwaiter().GetResult();
            _turnOne.Block.ShouldContain("Likes tea");
        }

        // AC9
        [Fact]
        public async Task AfterTheAgentIsSetToWork_BlockDoesNotHoldIt()
        {
            _harness.Mode = AIAgentMemoryMode.Work;

            (await _harness.RunTurnAsync(_turnOne.Session)).Block.ShouldNotContain("Likes tea");
        }

        // AC10
        [Fact]
        public async Task AfterThePersonalSwitchIsOff_BlockDoesNotHoldIt()
        {
            _harness.PersonalPreference = false;

            (await _harness.RunTurnAsync(_turnOne.Session)).Block.ShouldNotContain("Likes tea");
        }

        // R16a: the site's memory switch and personal policy rebuild the block too
        [Fact]
        public async Task AfterThePolicyIsNotAllowed_BlockDoesNotHoldIt()
        {
            _harness.Policy = AIPersonalMemoryPolicy.NotAllowed;

            (await _harness.RunTurnAsync(_turnOne.Session)).Block.ShouldNotContain("Likes tea");
        }

        // R16a: switching memory off for the site and on again builds the block again (an edit made meanwhile shows)
        [Fact]
        public async Task AfterTheSiteSwitchWasOffAndOn_BlockIsBuiltAgain()
        {
            var edited = _harness.Memory.Repository.Stored.Single();
            _harness.SiteEnabled = false;
            var off = await _harness.RunTurnAsync(_turnOne.Session);
            await _harness.Memory.Service.UpdateMemoryAsync(edited.Id, "Likes coffee", null, _harness.Memory.UserKey);
            _harness.SiteEnabled = true;

            (await _harness.RunTurnAsync(off.Session)).Block.ShouldContain("Likes coffee");
        }
    }

    // R16a: the block is built again when a mode or switch turns a layer on, not only when one turns off.
    // Without the rebuild the memory would reach the model only through the trailing note.
    public class GivenAWorkspaceChatOnAWorkAgentLaterSetToWorkAndPerson
    {
        private readonly MemoryTurn _nextTurn;

        public GivenAWorkspaceChatOnAWorkAgentLaterSetToWorkAndPerson()
        {
            var harness = new MemoryProviderHarness(AIAgentMemoryMode.Work);
            harness.Memory.Repository.Seed(harness.Memory.AboutYou, text: "Likes tea");
            var one = harness.RunTurnAsync().GetAwaiter().GetResult();
            one.Block.ShouldNotContain("Likes tea");

            harness.Mode = AIAgentMemoryMode.WorkAndPerson;
            _nextTurn = harness.RunTurnAsync(one.Session).GetAwaiter().GetResult();
        }

        [Fact]
        public void NextTurn_BlockHoldsTheAboutYouMemory() => _nextTurn.Block.ShouldContain("Likes tea");

        [Fact]
        public void NextTurn_HasNoChangeNote() => (_nextTurn.PendingSystemMessage ?? string.Empty).ShouldNotContain(ChangeNote);
    }

    public class GivenAWorkspaceChatWithThePersonalSwitchOffThatIsTurnedOn
    {
        [Fact]
        public async Task NextTurn_BlockHoldsTheAboutYouMemory()
        {
            var harness = new MemoryProviderHarness { PersonalPreference = false };
            harness.Memory.Repository.Seed(harness.Memory.AboutYou, text: "Likes tea");
            var one = await harness.RunTurnAsync();

            harness.PersonalPreference = true;

            (await harness.RunTurnAsync(one.Session)).Block.ShouldContain("Likes tea");
        }
    }

    // State saved in another shape, or garbled, counts as no state: the block is built again.
    public class GivenAWorkspaceChatWhoseSavedStateCannotBeRead
    {
        private readonly MemoryTurn _turn;

        public GivenAWorkspaceChatWhoseSavedStateCannotBeRead()
        {
            var harness = new MemoryProviderHarness();
            harness.Memory.Repository.Seed(harness.Memory.PrivateSpace, text: "Uses British spelling");
            var one = harness.RunTurnAsync().GetAwaiter().GetResult();

            harness.TamperSession = session => session.StateBag.SetValue(
                typeof(AIMemoryContextProvider).FullName!,
                "garbled",
                Microsoft.Extensions.AI.AIJsonUtilities.DefaultOptions);
            _turn = harness.RunTurnAsync(one.Session).GetAwaiter().GetResult();
        }

        [Fact]
        public void Run_BuildsTheBlockAgain() => _turn.Block.ShouldContain("Uses British spelling");

        [Fact]
        public void Run_HasNoChangeNote() => (_turn.PendingSystemMessage ?? string.Empty).ShouldNotContain(ChangeNote);
    }

    // The saved session holds only what the block needs of a memory.
    public class GivenAWorkspaceChatWithAMemory
    {
        [Fact]
        public async Task SavedSession_DoesNotHoldTheMemoryAuthorOrDates()
        {
            var harness = new MemoryProviderHarness();
            harness.Memory.Repository.Seed(harness.Memory.PrivateSpace, text: "Uses British spelling");

            var turn = await harness.RunTurnAsync();

            turn.SerializedSession.ShouldNotContain("createdByUserKey", Case.Insensitive);
        }
    }

    public class GivenAWorkspaceChatWhoseFrozenBlockHoldsMemoryA
    {
        private readonly MemoryTurn _nextTurn;
        private readonly AIMemory _a;

        public GivenAWorkspaceChatWhoseFrozenBlockHoldsMemoryA()
        {
            var harness = new MemoryProviderHarness();
            _a = harness.Memory.Repository.Seed(harness.Memory.PrivateSpace, text: "Dislikes semicolons");
            harness.Memory.Repository.Seed(harness.Memory.PrivateSpace, text: "Uses British spelling");
            var one = harness.RunTurnAsync().GetAwaiter().GetResult();
            one.SerializedSession.ShouldContain(_a.Text);

            harness.Memory.Service.DeleteMemoryAsync(_a.Id, harness.Memory.UserKey).GetAwaiter().GetResult();
            _nextTurn = harness.RunTurnAsync(one.Session).GetAwaiter().GetResult();
        }

        // AC11
        [Fact]
        public void AfterADelete_TheBlockDoesNotHoldIt() => _nextTurn.Block.ShouldNotContain(_a.Text);

        // AC11
        [Fact]
        public void AfterADelete_SessionStateDoesNotHoldIt() => _nextTurn.SerializedSession.ShouldNotContain(_a.Text);

        [Fact]
        public void AfterADelete_TheBlockKeepsTheOtherMemory() => _nextTurn.Block.ShouldContain("Uses British spelling");
    }

    #endregion
}
