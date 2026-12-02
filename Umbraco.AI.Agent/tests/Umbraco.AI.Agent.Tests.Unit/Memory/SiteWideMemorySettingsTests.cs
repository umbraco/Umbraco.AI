// MEM-02 — Site-wide memory settings (AC1-AC6; AC7, AC8 are screen-only)
using Shouldly;
using Umbraco.AI.Agent.Core.Agents;
using Umbraco.AI.Agent.Core.Memory;
using Umbraco.AI.Core.Settings;
using Xunit;

namespace Umbraco.AI.Agent.Tests.Unit.Memory;

// AC1, AC2: the server half (the registered defaults the AI Settings panel reads); AC3 and AC5 at the
// effective-memory level are in EffectiveMemoryTests; the toggle and
// dropdown themselves are checked by T17's live acceptance. AC3-AC6 go through the provider:
// Real entry point: AIMemoryContextProvider (T11) invoked as AIAgentFactory attaches it, with the real
// AIMemoryService + AIMemoryTools over an in-memory IAIMemoryRepository fake. "The memory block" is the
// text resource the provider appends to Umbraco.AI.AdditionalResources; "the tools" are AIContext.Tools.
public class SiteWideMemorySettingsTests
{
    #region Happy path

    public class GivenAFreshInstallWithTheAgentPackage
    {
        private readonly IReadOnlyList<AISettingDefinition> _definitions;

        public GivenAFreshInstallWithTheAgentPackage()
        {
            // The definitions AIMemorySettings registers with AISettingsProviders(); nothing saved, so
            // a read returns the definition's default.
            _definitions = new AIMemorySettings().GetDefinitions().ToList();
        }

        // AC1
        [Fact]
        public void MemoryEnabled_DefaultsToTrue()
        {
            _definitions.Single(d => d.Key == "Agent.Memory.Enabled").DefaultValue.ShouldBe(true);
        }

        // AC2
        [Fact]
        public void PersonalMemory_DefaultsToAllowed()
        {
            _definitions.Single(d => d.Key == "Agent.Memory.PersonalMemory").DefaultValue.ShouldBe(AIPersonalMemoryPolicy.Allowed);
        }
    }

    public class GivenTheSwitchWasOffAndIsSavedOnAgain
    {
        private readonly MemoryTurn _turn;
        private readonly AIMemory _saved;

        public GivenTheSwitchWasOffAndIsSavedOnAgain()
        {
            var harness = new MemoryProviderHarness(AIAgentMemoryMode.WorkAndPerson);
            _saved = harness.Memory.Repository.Seed(harness.Memory.AboutYou, text: "Likes tea");
            harness.SiteEnabled = false;
            harness.RunTurnAsync().GetAwaiter().GetResult();
            harness.SiteEnabled = true;
            _turn = harness.RunTurnAsync().GetAwaiter().GetResult();
        }

        // AC4
        [Fact]
        public void Run_MemoryBlockHoldsTheSavedMemories() => _turn.Block.ShouldContain(_saved.Text);
    }

    public class GivenPersonalMemoryIsNotAllowed
    {
        private readonly MemoryServiceHarness _harness = new() { Policy = AIPersonalMemoryPolicy.NotAllowed };

        // AC6
        [Fact]
        public async Task AboutYouMemories_AreStillStored()
        {
            _harness.Repository.SeedMany(_harness.AboutYou, 3);

            await _harness.Service.ListMemoriesAsync(_harness.AboutYou, _harness.UserKey);

            _harness.Repository.ActiveCount(_harness.AboutYou).ShouldBe(3);
        }
    }
    #endregion

    #region Sad path

    public class GivenTheSiteSwitchIsOffAndTheAgentIsWorkAndPerson
    {
        private readonly MemoryTurn _turn;

        public GivenTheSiteSwitchIsOffAndTheAgentIsWorkAndPerson()
        {
            var harness = new MemoryProviderHarness(AIAgentMemoryMode.WorkAndPerson) { SiteEnabled = false };
            harness.Memory.Repository.Seed(harness.Memory.AboutYou);
            harness.Memory.Repository.Seed(harness.Memory.PrivateSpace);
            _turn = harness.RunTurnAsync().GetAwaiter().GetResult();
        }

        // AC3
        [Fact]
        public void Run_GetsNoMemoryBlock() => _turn.Block.ShouldBeNull();

        // AC3
        [Fact]
        public void Run_GetsNoMemoryTools() => _turn.ToolNames.ShouldBeEmpty();
    }

    public class GivenPersonalMemoryIsNotAllowedAndTheAgentIsWorkAndPerson
    {
        private readonly MemoryTurn _turn;
        private readonly AIMemory _aboutYou;

        public GivenPersonalMemoryIsNotAllowedAndTheAgentIsWorkAndPerson()
        {
            var harness = new MemoryProviderHarness(AIAgentMemoryMode.WorkAndPerson) { Policy = AIPersonalMemoryPolicy.NotAllowed };
            _aboutYou = harness.Memory.Repository.Seed(harness.Memory.AboutYou, text: "Likes tea");
            harness.Memory.Repository.Seed(harness.Memory.PrivateSpace, text: "Uses British spelling");
            _turn = harness.RunTurnAsync().GetAwaiter().GetResult();
        }

        // AC5
        [Fact]
        public void Run_MemoryBlockHasNoAboutYouMemories() => _turn.Block.ShouldNotContain(_aboutYou.Text);

        // AC5 (the agent still works like a Work agent)
        [Fact]
        public void Run_MemoryBlockHoldsTheSpaceMemory() => _turn.Block.ShouldContain("Uses British spelling");
    }

    #endregion
}
