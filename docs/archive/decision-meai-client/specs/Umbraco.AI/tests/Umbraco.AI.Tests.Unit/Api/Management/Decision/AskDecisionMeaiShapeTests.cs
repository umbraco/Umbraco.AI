// DEC-12 — The decision/ask endpoint on the new shape (AC1-AC3, AC5, AC6).
#pragma warning disable UMBRACOAI_DECISION // Tests the experimental Decision controller
#pragma warning disable MEAI001 // M.E.AI's decision types are experimental

// The controller is the real entry point, constructed directly as AskDecisionControllerTests does;
// IAIDecisionService and IAIProfileService are the mocked collaborators.
//
// Requests are built by deserializing SPEC.md's wire shape, and responses are read by serializing the
// returned DecisionResponseModel, so the specs pin the JSON a backoffice caller sends and gets back,
// not the C# model class names T8 picks.
//
// ASSUMPTIONS (T8 builder confirms/adjusts): AskDecisionController keeps its constructor
// (IAIDecisionService, IAIProfileService, IAIExperimentalFeatures) and calls
// IAIDecisionService.GetDecisionAsync(Action<AIDecisionBuilder>, DecisionRequest, CancellationToken)
// with a one-question request.

using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.AI;
using Umbraco.AI.Core.Decision;
using Umbraco.AI.Core.Models;
using Umbraco.AI.Core.Profiles;
using Umbraco.AI.Core.Settings;
using Umbraco.AI.Web.Api.Management.Decision.Controllers;
using Umbraco.AI.Web.Api.Management.Decision.Models;

namespace Umbraco.AI.Tests.Unit.Api.Management.Decision;

public class AskDecisionMeaiShapeTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private static AskDecisionRequestModel Body(string json) => JsonSerializer.Deserialize<AskDecisionRequestModel>(json, Web)!;

    private static AskDecisionController CreateController(Mock<IAIDecisionService> decisionService, Mock<IAIProfileService>? profileService = null)
    {
        var experimental = new Mock<IAIExperimentalFeatures>();
        experimental.Setup(x => x.IsCapabilityEnabled(AICapability.Decision)).Returns(true);
        return new AskDecisionController(decisionService.Object, (profileService ?? new Mock<IAIProfileService>()).Object, experimental.Object);
    }

    /// <summary>Answers the only question in whatever request the controller sends.</summary>
    private static Mock<IAIDecisionService> ServiceAnswering(Func<DecisionQuestion, DecisionAnswer> answer)
    {
        var service = new Mock<IAIDecisionService>();
        service
            .Setup(x => x.GetDecisionAsync(It.IsAny<Action<AIDecisionBuilder>>(), It.IsAny<DecisionRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Action<AIDecisionBuilder> _, DecisionRequest r, CancellationToken _) => new DecisionResponse([answer(r.Questions[0])]));
        return service;
    }

    private static JsonElement ResponseJson(IActionResult result)
        => JsonSerializer.SerializeToElement((DecisionResponseModel)((OkObjectResult)result).Value!, Web);

    #region Happy path

    // AC1
    public class GivenAChoiceQuestionWithCandidatesNewsAndBlog
    {
        private readonly JsonElement _response;

        public GivenAChoiceQuestionWithCandidatesNewsAndBlog()
        {
            var service = ServiceAnswering(q => new ChoiceDecisionAnswer(
                q.Id, "news", [new DecisionProbability("news", 0.8), new DecisionProbability("blog", 0.2)]));
            var result = CreateController(service).Ask(Body("""
                {
                    "state": "Our new office opens in Aarhus on Monday.",
                    "question": {
                        "$type": "choice",
                        "instructions": "Which section does this belong in?",
                        "candidates": [ { "id": "news", "description": "News" }, { "id": "blog" } ]
                    }
                }
                """)).GetAwaiter().GetResult();
            _response = ResponseJson(result);
        }

        [Fact(Skip = "Pending")]
        public void HasTheChoiceType() => _response.GetProperty("$type").GetString().ShouldBe("choice");

        [Fact(Skip = "Pending")]
        public void HasASelectedCandidateIdOfNewsOrBlog()
            => _response.GetProperty("selectedCandidateId").GetString().ShouldBeOneOf("news", "blog");
    }

    // AC2
    public class GivenAScoreQuestionWhoseLevelsHaveNoIds
    {
        private readonly JsonElement _response;

        public GivenAScoreQuestionWhoseLevelsHaveNoIds()
        {
            // Answers over whatever level ids the controller assigned, so the keys come from the controller.
            var service = ServiceAnswering(q => new ScoreDecisionAnswer(
                q.Id,
                2,
                ((ScoreDecisionQuestion)q).Levels.Select((l, i) => new DecisionProbability(l.Id, i == 2 ? 0.8 : 0.1)).ToList()));
            var result = CreateController(service).Ask(Body("""
                {
                    "question": {
                        "$type": "score",
                        "instructions": "How well written is this?",
                        "levels": [ { "description": "Poor" }, { "description": "Fair" }, { "description": "Good" } ]
                    }
                }
                """)).GetAwaiter().GetResult();
            _response = ResponseJson(result);
        }

        [Fact(Skip = "Pending")]
        public void KeysProbabilitiesByPosition()
            => _response.GetProperty("probabilities").EnumerateObject().Select(p => p.Name).ShouldBe(["0", "1", "2"]);
    }

    // AC3
    public class GivenTheModelRefusesTheQuestion
    {
        private readonly JsonElement _response;

        public GivenTheModelRefusesTheQuestion()
        {
            var service = ServiceAnswering(q => new UnansweredDecisionAnswer(q.Id, DecisionKind.Binary) { Reason = DecisionUnansweredReason.Refusal });
            var result = CreateController(service).Ask(Body("""
                { "question": { "$type": "binary", "instructions": "Is this person lying?" } }
                """)).GetAwaiter().GetResult();
            _response = ResponseJson(result);
        }

        [Fact(Skip = "Pending")]
        public void HasTheUnansweredType() => _response.GetProperty("$type").GetString().ShouldBe("unanswered");

        [Fact(Skip = "Pending")]
        public void HasTheQuestionsKind() => _response.GetProperty("kind").GetString().ShouldBe("binary");

        [Fact(Skip = "Pending")]
        public void HasTheReason() => _response.GetProperty("reason").GetString().ShouldBe("refusal");
    }

    #endregion

    #region Sad path

    // AC5
    public class GivenAChoiceQuestionWithOneCandidate
    {
        private readonly IActionResult _result = CreateController(new Mock<IAIDecisionService>()).Ask(Body("""
            {
                "question": {
                    "$type": "choice",
                    "instructions": "Which section?",
                    "candidates": [ { "id": "news" } ]
                }
            }
            """)).GetAwaiter().GetResult();

        [Fact(Skip = "Pending")]
        public void ReturnsBadRequest() => _result.ShouldBeOfType<BadRequestObjectResult>();

        [Fact(Skip = "Pending")]
        public void ProblemDetailIsAboutTheCandidateCount()
            => ((ProblemDetails)((BadRequestObjectResult)_result).Value!).Detail.ShouldContain("candidate");
    }

    // AC6
    public class GivenAProfileThatDoesNotExist
    {
        [Fact(Skip = "Pending")]
        public async Task ReturnsNotFound()
        {
            var profileService = new Mock<IAIProfileService>();
            profileService
                .Setup(x => x.GetProfileByAliasAsync("missing-profile", It.IsAny<CancellationToken>()))
                .ReturnsAsync((AIProfile?)null);

            var result = await CreateController(new Mock<IAIDecisionService>(), profileService).Ask(Body("""
                { "profileIdOrAlias": "missing-profile", "question": { "$type": "binary", "instructions": "Is this spam?" } }
                """));

            result.ShouldBeOfType<NotFoundObjectResult>();
        }
    }

    #endregion
}
