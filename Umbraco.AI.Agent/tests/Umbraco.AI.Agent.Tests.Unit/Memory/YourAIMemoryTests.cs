// MEM-12 — Your AI memory (server side of AC1, AC2, AC4, AC5, AC7-AC9, AC14, AC16; AC15 is a screen line in memory/user-profile-app)
using Microsoft.AspNetCore.Mvc;
using Shouldly;
using Umbraco.AI.Agent.Core.Agents;
using Umbraco.AI.Agent.Core.Memory;
using Umbraco.AI.Agent.Web.Api.Management.Memory.Models;
using Xunit;

namespace Umbraco.AI.Agent.Tests.Unit.Memory;

// Real entry point: the memory Management API controllers (T14) over AIMemoryService, plus the
// provider for AC5. The screen (grouping, paused/off headers, hidden switch, empty state) is checked
// by T19's live acceptance: the Agent backoffice has no test harness.
public class YourAIMemoryTests
{
    private static MineMemoryResponseModel GetMine(MemoryApiHarness harness)
        => harness.Mine().GetMineMemories().GetAwaiter().GetResult()
            .ShouldBeOfType<OkObjectResult>().Value.ShouldBeOfType<MineMemoryResponseModel>();

    #region Happy path

    public class GivenAboutYouAndPrivateMemoriesWithTwoAgents
    {
        private readonly MemoryApiHarness _harness = new();
        private readonly Core.Agents.AIAgent _agentA;
        private readonly Core.Agents.AIAgent _agentB;
        private readonly MineMemoryResponseModel _response;

        public GivenAboutYouAndPrivateMemoriesWithTwoAgents()
        {
            _agentA = _harness.AddAgent("Agent A");
            _agentB = _harness.AddAgent("Agent B");
            _harness.AddAgent("Agent C, no memories");
            _harness.Repository.Seed(_harness.AboutYou, text: "Likes tea");
            _harness.Repository.Seed(_harness.PrivateSpace(_agentA));
            _harness.Repository.Seed(_harness.PrivateSpace(_agentB));
            _response = GetMine(_harness);
        }

        // AC1
        [Fact]
        public void GetMine_ReturnsOneGroupPerAgent()
            => _response.Agents.Select(a => a.AgentId).ShouldBe(new[] { _agentA.Id, _agentB.Id }, ignoreOrder: true);

        [Fact]
        public void GetMine_ReturnsTheAgentName()
            => _response.Agents.Select(a => a.AgentName).ShouldBe(new[] { "Agent A", "Agent B" });

        [Fact]
        public void GetMine_ReturnsAboutYou()
            => _response.AboutYou.Single().Text.ShouldBe("Likes tea");
    }

    public class GivenAUserWithALesson
    {
        private readonly MineMemoryResponseModel _response;

        public GivenAUserWithALesson()
        {
            var harness = new MemoryApiHarness();
            var agent = harness.AddAgent("Agent A");
            harness.Repository.Seed(harness.PrivateSpace(agent), kind: AIMemoryKind.Lesson);
            _response = GetMine(harness);
        }

        // AC2
        [Fact]
        public void GetMine_ReturnsKindLesson()
            => _response.Agents.Single().Memories.Single().Kind.ShouldBe("lesson");
    }

    public class GivenAUserDeletesAMemory
    {
        private readonly MemoryApiHarness _harness = new();
        private readonly AIMemory _memory;
        private readonly IActionResult _result;

        public GivenAUserDeletesAMemory()
        {
            _memory = _harness.Repository.Seed(_harness.AboutYou);
            _result = _harness.Delete().DeleteMemory(_memory.Id).GetAwaiter().GetResult();
        }

        [Fact]
        public void Delete_ReturnsNoContent() => _result.ShouldBeOfType<NoContentResult>();

        // AC4
        [Fact]
        public void Delete_RemovesItFromStorage() => _harness.Repository.Find(_memory.Id).ShouldBeNull();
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
        private readonly MineMemoryResponseModel _response;

        public GivenAUserWhoTurnedTheSwitchOnUnderOptIn()
        {
            var harness = new MemoryApiHarness { Policy = AIPersonalMemoryPolicy.OptIn };
            harness.Preferences().UpdateMinePreferences(new UpdateMinePreferencesRequestModel { AboutYouEnabled = true }).GetAwaiter().GetResult();
            harness.Policy = AIPersonalMemoryPolicy.Allowed;
            harness.Policy = AIPersonalMemoryPolicy.OptIn;
            _response = GetMine(harness);
        }

        // AC9
        [Fact]
        public void GetMine_SwitchIsOn() => _response.AboutYouEnabled.ShouldBeTrue();
    }

    public class GivenAUserWithNoAISectionAccess
    {
        // The harness grants backoffice access only: the controller asks for no AI section.
        private readonly MineMemoryResponseModel _response;

        public GivenAUserWithNoAISectionAccess()
        {
            var harness = new MemoryApiHarness { Policy = AIPersonalMemoryPolicy.OptIn };
            var agent = harness.AddAgent("Quiet agent", AIAgentMemoryMode.Off);
            harness.Repository.Seed(harness.PrivateSpace(agent));
            _response = GetMine(harness);
        }

        // AC14
        [Fact]
        public void GetMine_HoldsTheSiteMemoryEnabledState() => _response.SiteMemoryEnabled.ShouldBeTrue();

        // AC14
        [Fact]
        public void GetMine_HoldsThePersonalMemoryPolicy() => _response.PersonalMemoryPolicy.ShouldBe("optIn");

        // AC14
        [Fact]
        public void GetMine_HoldsEachAgentsMemoryOff() => _response.Agents.Single().MemoryOff.ShouldBeTrue();

        [Fact]
        public void GetMine_NeedsOnlyBackOfficeAccess()
            => typeof(Umbraco.AI.Agent.Web.Api.Management.Memory.Controllers.MineMemoryController)
                .GetCustomAttributes(inherit: true)
                .OfType<Microsoft.AspNetCore.Authorization.AuthorizeAttribute>()
                .Select(a => a.Policy)
                .ShouldBe(new[] { Umbraco.Cms.Web.Common.Authorization.AuthorizationPolicies.BackOfficeAccess }, ignoreOrder: true);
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
        private readonly MineMemoryResponseModel _response = GetMine(new MemoryApiHarness { Policy = AIPersonalMemoryPolicy.OptIn });

        // AC8
        [Fact]
        public void GetMine_SwitchIsOff() => _response.AboutYouEnabled.ShouldBeFalse();
    }

    public class GivenPersonalMemoryNotAllowed
    {
        private readonly MemoryApiHarness _harness = new() { Policy = AIPersonalMemoryPolicy.NotAllowed };

        // AC16
        [Fact]
        public async Task PutPreferences_ReturnsBadRequest()
            => (await _harness.Preferences().UpdateMinePreferences(new UpdateMinePreferencesRequestModel { AboutYouEnabled = true }))
                .ShouldBeOfType<BadRequestObjectResult>();

        [Fact]
        public async Task PutPreferences_StoresNothing()
        {
            await _harness.Preferences().UpdateMinePreferences(new UpdateMinePreferencesRequestModel { AboutYouEnabled = true });

            (await _harness.Preference.GetAboutYouEnabledAsync(_harness.UserKey)).ShouldBeNull();
        }
    }

    #endregion
}
