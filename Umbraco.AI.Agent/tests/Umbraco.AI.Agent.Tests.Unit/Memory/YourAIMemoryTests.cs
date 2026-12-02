// MEM-12 — Your AI memory (server side of AC1, AC2, AC4, AC5, AC7-AC9, AC14, AC16; AC15 is a screen line in memory/user-profile-app)
using Shouldly;
using Umbraco.AI.Agent.Core.Memory;
using Xunit;

namespace Umbraco.AI.Agent.Tests.Unit.Memory;

// Real entry point: the memory Management API controllers (T14) over AIMemoryService, plus the
// provider for AC5. The screen (grouping, paused/off headers, hidden switch, empty state) is checked
// by T19's live acceptance: the Agent backoffice has no test harness.
//
// Pending specs: each body is the intended arrange/act/assert as comments, so this file compiles
// before the types exist. The builder replaces the comments with code and removes the Skip.
public class YourAIMemoryTests
{
    #region Happy path

    public class GivenAboutYouAndPrivateMemoriesWithTwoAgents
    {
        public GivenAboutYouAndPrivateMemoriesWithTwoAgents()
        {
            // User has "about you" memories and user-agent memories with agents A and B.
        }

        // AC1
        [Fact(Skip = "Pending")]
        public void GetMine_ReturnsOneGroupPerAgent()
        {
            // When: GET memories/mine
            // Then: response.Agents.Select(a => a.AgentId).ShouldBe(new[] { agentA, agentB }, ignoreOrder: true);
        }
    }

    public class GivenAUserWithALesson
    {
        public GivenAUserWithALesson()
        {
            // User has a lesson in a user-agent space.
        }

        // AC2
        [Fact(Skip = "Pending")]
        public void GetMine_ReturnsKindLesson()
        {
            // When: GET memories/mine
            // Then: response.Agents.Single().Memories.Single().Kind.ShouldBe("lesson");
        }
    }

    public class GivenAUserDeletesAMemory
    {
        public GivenAUserDeletesAMemory()
        {
            // User owns a memory; DELETE memories/{id}.
        }

        // AC4
        [Fact(Skip = "Pending")]
        public void Delete_RemovesItFromStorage()
        {
            // When: the repository is read
            // Then: repository.Find(memory.Id).ShouldBeNull();
        }
    }

    public class GivenAUserWhoTurnedTheSwitchOff
    {
        private readonly MemoryServiceHarness _harness = new() { PersonalSwitchOn = false };

        // AC7
        [Fact]
        public async Task AboutYouMemories_AreStillStored()
        {
            _harness.Repository.SeedMany(_harness.AboutYou, 3);

            (await _harness.Service.ListMemoriesAsync(_harness.AboutYou, _harness.UserKey)).Result!.Count.ShouldBe(3);
        }
    }
    public class GivenAUserWhoTurnedTheSwitchOnUnderOptIn
    {
        public GivenAUserWhoTurnedTheSwitchOnUnderOptIn()
        {
            // Policy OptIn; PUT preferences { aboutYouEnabled: true }; policy saved Allowed, then OptIn.
        }

        // AC9
        [Fact(Skip = "Pending")]
        public void GetMine_SwitchIsOn()
        {
            // When: GET memories/mine
            // Then: response.AboutYouEnabled.ShouldBeTrue();
        }
    }

    public class GivenAUserWithNoAISectionAccess
    {
        public GivenAUserWithNoAISectionAccess()
        {
            // User has no AI section access; site memory on, personal policy OptIn, one agent with memory off.
        }

        // AC14
        [Fact(Skip = "Pending")]
        public void GetMine_HoldsTheSiteMemoryEnabledState()
        {
            // When: the user calls GET memories/mine
            // Then: response.SiteMemoryEnabled.ShouldBeTrue();
        }

        // AC14
        [Fact(Skip = "Pending")]
        public void GetMine_HoldsThePersonalMemoryPolicy()
        {
            // When: the user calls GET memories/mine
            // Then: response.PersonalMemoryPolicy.ShouldBe(AIPersonalMemoryPolicy.OptIn);
        }

        // AC14
        [Fact(Skip = "Pending")]
        public void GetMine_HoldsEachAgentsMemoryOff()
        {
            // When: the user calls GET memories/mine
            // Then: response.Agents.Single().MemoryOff.ShouldBeTrue();
        }
    }

    #endregion

    #region Sad path

    public class GivenAWorkAndPersonAgentAndTheSwitchTurnedOff
    {
        private readonly MemoryTurn _turn;
        private readonly AIMemory _aboutYou;

        public GivenAWorkAndPersonAgentAndTheSwitchTurnedOff()
        {
            // The switch the user flips on Your AI is stored as the user's preference.
            var harness = new MemoryProviderHarness(Umbraco.AI.Agent.Core.Agents.AIAgentMemoryMode.WorkAndPerson) { PersonalPreference = false };
            _aboutYou = harness.Memory.Repository.Seed(harness.Memory.AboutYou, text: "Likes tea");
            _turn = harness.RunTurnAsync().GetAwaiter().GetResult();
        }

        // AC5
        [Fact]
        public void Run_MemoryBlockHasNoAboutYouMemories() => _turn.Block.ShouldNotContain(_aboutYou.Text);
    }

    public class GivenOptInAndAUserWhoNeverTouchedTheSwitch
    {
        public GivenOptInAndAUserWhoNeverTouchedTheSwitch()
        {
            // Policy OptIn; no IUserDataService row for the user.
        }

        // AC8
        [Fact(Skip = "Pending")]
        public void GetMine_SwitchIsOff()
        {
            // When: GET memories/mine
            // Then: response.AboutYouEnabled.ShouldBeFalse();
        }
    }

    public class GivenPersonalMemoryNotAllowed
    {
        public GivenPersonalMemoryNotAllowed()
        {
            // Site personal memory policy is NotAllowed.
        }

        // AC16
        [Fact(Skip = "Pending")]
        public void PutPreferences_ReturnsBadRequest()
        {
            // When: a user calls PUT /mine/preferences { aboutYouEnabled: true }
            // Then: response.StatusCode.ShouldBe(400);
        }
    }

    #endregion
}
