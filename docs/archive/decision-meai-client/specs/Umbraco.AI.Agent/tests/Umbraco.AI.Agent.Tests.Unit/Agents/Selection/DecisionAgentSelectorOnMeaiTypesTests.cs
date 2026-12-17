// DEC-9 — Agent, guardrail and grader callers keep working (AC1, AC5: the Copilot agent selector).
//
// Drives the real DecisionAgentSelector through SelectAgentAsync, with IAIDecisionService,
// IAIProfileService and IAIExperimentalFeatures mocked, as DecisionAgentSelectorTests does.
//
// ASSUMPTION (T9 builder confirms/adjusts): the selector calls
// IAIDecisionService.GetDecisionAsync(Action<AIDecisionBuilder>, DecisionRequest, CancellationToken)
// with one ChoiceDecisionQuestion whose candidate ids are the agents' ids ("D" format).
#pragma warning disable UMBRACOAI_DECISION
#pragma warning disable MEAI001 // M.E.AI's decision types are experimental

using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Moq;
using Shouldly;
using Umbraco.AI.Agent.Core.Agents.Selection;
using Umbraco.AI.Core.Decision;
using Umbraco.AI.Core.Models;
using Umbraco.AI.Core.Profiles;
using Umbraco.AI.Core.Settings;
using Xunit;
using static Umbraco.AI.Agent.Tests.Unit.Agents.Selection.AgentSelectionTestBuilders;
using UmbracoAIAgent = Umbraco.AI.Agent.Core.Agents.AIAgent;

namespace Umbraco.AI.Agent.Tests.Unit.Agents.Selection;

public class DecisionAgentSelectorOnMeaiTypesTests
{
    private static readonly UmbracoAIAgent AgentA =
        CreateAgent(Guid.Parse("aaaaaaaa-0000-0000-0000-000000000001"), "agent-a", description: "Handles topic A");
    private static readonly UmbracoAIAgent AgentB =
        CreateAgent(Guid.Parse("bbbbbbbb-0000-0000-0000-000000000002"), "agent-b", description: "Handles topic B");
    private static readonly UmbracoAIAgent AgentC =
        CreateAgent(Guid.Parse("cccccccc-0000-0000-0000-000000000003"), "agent-c", description: "Handles topic C");

    private static AIAgentSelectionResult? Select(Func<ChoiceDecisionQuestion, DecisionAnswer> answer)
    {
        var decisionService = new Mock<IAIDecisionService>();
        decisionService
            .Setup(s => s.GetDecisionAsync(It.IsAny<Action<AIDecisionBuilder>>(), It.IsAny<DecisionRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Action<AIDecisionBuilder> _, DecisionRequest r, CancellationToken _) =>
                new DecisionResponse([answer((ChoiceDecisionQuestion)r.Questions[0])]));
        var profileService = new Mock<IAIProfileService>();
        profileService
            .Setup(x => x.HasDefaultProfileAsync(AICapability.Decision, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        var experimental = new Mock<IAIExperimentalFeatures>();
        experimental.Setup(x => x.IsCapabilityEnabled(AICapability.Decision)).Returns(true);

        var selector = new DecisionAgentSelector(
            decisionService.Object, profileService.Object, experimental.Object, Mock.Of<ILogger<DecisionAgentSelector>>());

        return selector.SelectAgentAsync(CreateRequest([AgentA, AgentB, AgentC])).GetAwaiter().GetResult();
    }

    #region Happy path

    // AC1
    public class GivenTheModelSelectsAgentBsId
    {
        private readonly AIAgentSelectionResult? _result = Select(q => new ChoiceDecisionAnswer(
            q.Id,
            AgentB.Id.ToString("D"),
            q.Candidates.Select(c => new DecisionProbability(c.Id, c.Id == AgentB.Id.ToString("D") ? 0.8 : 0.1)).ToList()));

        [Fact(Skip = "Pending")]
        public void ChoosesAgentB() => _result!.Agent.ShouldBe(AgentB);
    }

    #endregion

    #region Sad path

    // AC5
    public class GivenTheModelReturnsUnanswered
    {
        private readonly AIAgentSelectionResult? _result = Select(q => new UnansweredDecisionAnswer(q.Id, DecisionKind.Choice)
        {
            Reason = DecisionUnansweredReason.Refusal,
        });

        [Fact(Skip = "Pending")]
        public void ReturnsNoAgentSoTheNextSelectorDecides() => _result.ShouldBeNull();
    }

    #endregion
}
