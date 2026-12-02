// MEM-03 — Memory mode per agent (AC1-AC8)
using Microsoft.Extensions.Logging.Abstractions;

using Moq;

using Shouldly;

using Umbraco.AI.Agent.Core.Agents;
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
//
// Pending specs: each body is the intended arrange/act/assert as comments, so this file compiles
// before the types exist. The builder replaces the comments with code and removes the Skip.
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
                Mock.Of<ICoreScopeProvider>(),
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
        public GivenAnAgentSetToOffAndAUserWithMemories()
        {
            // Agent MemoryMode = Off; user has "about you" and "you + this agent" memories.
        }

        // AC3
        [Fact(Skip = "Pending")]
        public void Run_HasNoMemoryBlock()
        {
            // When: the user chats with it
            // Then: memoryBlock.ShouldBeNull();
        }
    }

    public class GivenAnAgentSetToOff
    {
        public GivenAnAgentSetToOff()
        {
            // Agent MemoryMode = Off.
        }

        // AC4
        [Fact(Skip = "Pending")]
        public void Run_HasNoMemoryTools()
        {
            // When: the user chats with it
            // Then: (aiContext?.Tools ?? []).ShouldBeEmpty();  // no remember / forget
        }
    }

    public class GivenAWorkAgentAndAUserWithAboutYouMemories
    {
        public GivenAWorkAgentAndAUserWithAboutYouMemories()
        {
            // Agent MemoryMode = Work; user has "about you" memories.
        }

        // AC5
        [Fact(Skip = "Pending")]
        public void Run_MemoryBlockHasNoAboutYouMemories()
        {
            // When: the user chats with it
            // Then: memoryBlock.ShouldNotContain(aboutYouMemory.Text);
        }
    }

    public class GivenAWorkAndPersonAgentWithBothLayers
    {
        public GivenAWorkAndPersonAgentWithBothLayers()
        {
            // Agent MemoryMode = WorkAndPerson; user has an "about you" memory and a memory in the
            // chat's space (user-agent).
        }

        // AC6
        [Fact(Skip = "Pending")]
        public void Run_MemoryBlockHoldsTheAboutYouMemory()
        {
            // When: the user chats with it
            // Then: memoryBlock.ShouldContain(aboutYou.Text);
        }

        // AC6
        [Fact(Skip = "Pending")]
        public void Run_MemoryBlockHoldsTheSpaceMemory()
        {
            // When: the user chats with it
            // Then: memoryBlock.ShouldContain(spaceMemory.Text);
        }
    }

    public class GivenAnAgentWithSavedMemoriesSwitchedFromOffToWork
    {
        public GivenAnAgentWithSavedMemoriesSwitchedFromOffToWork()
        {
            // Agent has saved space memories; MemoryMode Off, then saved as Work.
        }

        // AC8
        [Fact(Skip = "Pending")]
        public void Run_MemoryBlockHoldsTheSavedSpaceMemories()
        {
            // When: a user chats with it
            // Then: memoryBlock.ShouldContain(spaceMemory.Text);
        }
    }

    #endregion

    #region Sad path

    public class GivenAWorkAgent
    {
        public GivenAWorkAgent()
        {
            // Agent MemoryMode = Work; tools taken from the provider's AIContext.
        }

        // AC7
        [Fact(Skip = "Pending")]
        public void RememberAboutYou_IsNotSavedWithAReason()
        {
            // When: remember is called with layer: "about_you"
            // Then: (result.Status, string.IsNullOrEmpty(result.Reason)).ShouldBe(("not_saved", false));
        }
    }

    #endregion
}
