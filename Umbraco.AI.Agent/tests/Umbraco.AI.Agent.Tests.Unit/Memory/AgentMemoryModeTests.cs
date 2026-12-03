// MEM-03 — Memory mode per agent (AC1-AC8)
using System.Text.Json;

using Microsoft.Extensions.Logging.Abstractions;

using Moq;

using Shouldly;

using Umbraco.AI.Agent.Core.Agents;
using Umbraco.AI.Agent.Core.Memory;
using Umbraco.AI.Agent.Web.Api.Management.Agent.Mapping;
using Umbraco.AI.Agent.Web.Api.Management.Agent.Models;
using Umbraco.Cms.Core.Mapping;
using Umbraco.Cms.Core.Scoping;
using Umbraco.Cms.Core.Strings;

using Xunit;

namespace Umbraco.AI.Agent.Tests.Unit.Memory;

// AC1, AC2: AIStandardAgentConfig and AgentMapDefinition (as in Api/AgentMapDefinitionTests); the
// dropdown is checked by T16's live acceptance. AC3-AC8 go through the provider:
// Real entry point: AIMemoryContextProvider (T11) invoked as AIAgentFactory attaches it, with the real
// AIMemoryService + AIMemoryTools over an in-memory IAIMemoryRepository fake. "The memory block" is the
// text resource the provider appends to Umbraco.AI.AdditionalResources; "the tools" are AIContext.Tools.
public class AgentMemoryModeTests
{
    #region Happy path

    public class GivenANewAgent
    {
        private readonly AIStandardAgentConfig _config;

        public GivenANewAgent()
        {
            _config = new AIStandardAgentConfig();
        }

        // AC1
        [Fact]
        public void MemoryMode_DefaultsToOff()
        {
            _config.MemoryMode.ShouldBe(AIAgentMemoryMode.Off);
        }

        // AC1: an agent saved before the setting existed carries no value in its JSON
        [Fact]
        public void ConfigSavedWithoutMemoryMode_ReadsAsOff()
        {
            var config = (AIStandardAgentConfig?)AIAgentConfigSerializer.Deserialize(
                AIAgentType.Standard, "{\"instructions\":\"hi\"}");

            config!.MemoryMode.ShouldBe(AIAgentMemoryMode.Off);
        }
    }

    public class GivenAnAgentSavedWithWorkOnly
    {
        private readonly AgentResponseModel _response;
        private readonly AIAgent _agent;

        public GivenAnAgentSavedWithWorkOnly()
        {
            var mapper = new UmbracoMapper(
                new MapDefinitionCollection(() => new IMapDefinition[]
                {
                    new AgentMapDefinition(Mock.Of<IShortStringHelper>())
                }),
                TestCoreScopeProvider.Create(),
                NullLogger<UmbracoMapper>.Instance);

            _agent = mapper.Map<AIAgent>(new CreateAgentRequestModel
            {
                Alias = "test-agent",
                Name = "Test Agent",
                AgentType = "standard",
                Config = new StandardAgentConfigModel { MemoryMode = "work" }
            })!;

            _agent.Id = Guid.NewGuid();
            _response = mapper.Map<AgentResponseModel>(_agent)!;
        }

        // AC2
        [Fact]
        public void AgentConfig_ReturnsWork()
        {
            ((StandardAgentConfigModel)_response.Config!).MemoryMode.ShouldBe("work");
        }

        // AC2: the stored JSON names the mode in camelCase
        [Fact]
        public void StoredConfig_WritesMemoryModeAsWork()
        {
            AIAgentConfigSerializer.Serialize(_agent.Config).ShouldContain("\"memoryMode\":\"work\"", Case.Sensitive);
        }

        // AC2: a config stored with the numeric value still reads as Work
        [Fact]
        public void ConfigStoredWithNumericMemoryMode_ReadsAsWork()
        {
            var config = (AIStandardAgentConfig?)AIAgentConfigSerializer.Deserialize(
                AIAgentType.Standard, "{\"memoryMode\":1}");

            config!.MemoryMode.ShouldBe(AIAgentMemoryMode.Work);
        }

        // AC2: the mode survives the JSON the config is stored as
        [Fact]
        public void StoredConfig_ReadsBackAsWork()
        {
            var json = AIAgentConfigSerializer.Serialize(_agent.Config);
            var config = (AIStandardAgentConfig?)AIAgentConfigSerializer.Deserialize(AIAgentType.Standard, json);

            config!.MemoryMode.ShouldBe(AIAgentMemoryMode.Work);
        }
    }

    public class GivenAnAgentSetToOffAndAUserWithMemories
    {
        private readonly MemoryTurn _turn;

        public GivenAnAgentSetToOffAndAUserWithMemories()
        {
            var harness = new MemoryProviderHarness(AIAgentMemoryMode.Off);
            harness.Memory.Repository.Seed(harness.Memory.AboutYou);
            harness.Memory.Repository.Seed(harness.Memory.PrivateSpace);
            _turn = harness.RunTurnAsync().GetAwaiter().GetResult();
        }

        // AC3
        [Fact]
        public void Run_HasNoMemoryBlock() => _turn.Block.ShouldBeNull();
    }

    public class GivenAnAgentSetToOff
    {
        private readonly MemoryTurn _turn = new MemoryProviderHarness(AIAgentMemoryMode.Off).RunTurnAsync().GetAwaiter().GetResult();

        // AC4
        [Fact]
        public void Run_HasNoMemoryTools() => _turn.ToolNames.ShouldBeEmpty();
    }

    public class GivenAWorkAgentAndAUserWithAboutYouMemories
    {
        private readonly MemoryTurn _turn;
        private readonly AIMemory _aboutYou;
        private readonly AIMemory _space;

        public GivenAWorkAgentAndAUserWithAboutYouMemories()
        {
            var harness = new MemoryProviderHarness(AIAgentMemoryMode.Work);
            _aboutYou = harness.Memory.Repository.Seed(harness.Memory.AboutYou, text: "Likes tea");
            _space = harness.Memory.Repository.Seed(harness.Memory.PrivateSpace, text: "Uses British spelling");
            _turn = harness.RunTurnAsync().GetAwaiter().GetResult();
        }

        // AC5
        [Fact]
        public void Run_MemoryBlockHasNoAboutYouMemories() => _turn.Block.ShouldNotContain(_aboutYou.Text);

        // AC5 (the space layer is still read)
        [Fact]
        public void Run_MemoryBlockHoldsTheSpaceMemory() => _turn.Block.ShouldContain(_space.Text);
    }

    public class GivenAWorkAndPersonAgentWithBothLayers
    {
        private readonly MemoryTurn _turn;
        private readonly AIMemory _aboutYou;
        private readonly AIMemory _space;

        public GivenAWorkAndPersonAgentWithBothLayers()
        {
            var harness = new MemoryProviderHarness(AIAgentMemoryMode.WorkAndPerson);
            _aboutYou = harness.Memory.Repository.Seed(harness.Memory.AboutYou, text: "Likes tea");
            _space = harness.Memory.Repository.Seed(harness.Memory.PrivateSpace, text: "Uses British spelling");
            _turn = harness.RunTurnAsync().GetAwaiter().GetResult();
        }

        // AC6
        [Fact]
        public void Run_MemoryBlockHoldsTheAboutYouMemory() => _turn.Block.ShouldContain(_aboutYou.Text);

        // AC6
        [Fact]
        public void Run_MemoryBlockHoldsTheSpaceMemory() => _turn.Block.ShouldContain(_space.Text);
    }

    public class GivenAnAgentWithSavedMemoriesSwitchedFromOffToWork
    {
        private readonly MemoryTurn _turn;
        private readonly AIMemory _space;

        public GivenAnAgentWithSavedMemoriesSwitchedFromOffToWork()
        {
            var harness = new MemoryProviderHarness(AIAgentMemoryMode.Off);
            _space = harness.Memory.Repository.Seed(harness.Memory.PrivateSpace, text: "Uses British spelling");
            harness.RunTurnAsync().GetAwaiter().GetResult();
            harness.Mode = AIAgentMemoryMode.Work;
            _turn = harness.RunTurnAsync().GetAwaiter().GetResult();
        }

        // AC8
        [Fact]
        public void Run_MemoryBlockHoldsTheSavedSpaceMemories() => _turn.Block.ShouldContain(_space.Text);
    }

    // A chat on a Work or WorkAndPerson agent that is then set to Off keeps no old list for when it is turned on again.
    public class GivenAWorkspaceChatWhoseAgentWasSetToOffAndBackOn
    {
        private readonly MemoryTurn _afterOn;
        private readonly AIMemory _early;

        public GivenAWorkspaceChatWhoseAgentWasSetToOffAndBackOn()
        {
            var harness = new MemoryProviderHarness(AIAgentMemoryMode.Work);
            _early = harness.Memory.Repository.Seed(harness.Memory.PrivateSpace, text: "Early memory");
            var first = harness.RunTurnAsync().GetAwaiter().GetResult();

            harness.Mode = AIAgentMemoryMode.Off;
            var off = harness.RunTurnAsync(first.Session).GetAwaiter().GetResult();

            harness.Memory.Service.DeleteMemoryAsync(_early.Id, harness.Memory.UserKey).GetAwaiter().GetResult();
            harness.Mode = AIAgentMemoryMode.Work;
            _afterOn = harness.RunTurnAsync(off.Session).GetAwaiter().GetResult();
        }

        [Fact]
        public void BackOn_BlockIsBuiltAgainWithoutTheDeletedMemory() => _afterOn.Block.ShouldNotContain(_early.Text);

        [Fact]
        public void BackOn_NoChangeNoteIsAdded() => (_afterOn.PendingSystemMessage ?? string.Empty).ShouldNotContain("changed since this chat started");
    }

    #endregion

    #region Sad path

    public class GivenAWorkAgent
    {
        private readonly JsonElement _result;

        public GivenAWorkAgent()
            => _result = new MemoryToolsHarness(aboutYouAllowed: false)
                .CallAsync("remember", new { text = "Likes tea", layer = "about_you" }).GetAwaiter().GetResult();

        // AC7: the tools of a Work run are built with "about you" off
        [Fact]
        public void RememberAboutYou_IsNotSavedWithAReason()
            => (MemoryToolsHarness.Status(_result), string.IsNullOrEmpty(MemoryToolsHarness.Reason(_result))).ShouldBe(("not_saved", false));
    }

    // AC7: the same, with the tools the provider offers on a Work agent
    public class GivenAWorkAgentRunThroughTheProvider
    {
        private readonly MemoryProviderHarness _harness = new(AIAgentMemoryMode.Work);
        private readonly MemoryTurn _turn;

        public GivenAWorkAgentRunThroughTheProvider()
            => _turn = _harness.RunTurnAsync(null, null, ("remember", new { text = "Likes tea", layer = "about_you" })).GetAwaiter().GetResult();

        [Fact]
        public void RememberAboutYou_StoresNothing() => _harness.Memory.Repository.Stored.ShouldBeEmpty();

        [Fact]
        public void Run_OffersTheTools() => _turn.ToolNames.ShouldBe(["remember", "forget"], ignoreOrder: true);
    }

    #endregion
}
