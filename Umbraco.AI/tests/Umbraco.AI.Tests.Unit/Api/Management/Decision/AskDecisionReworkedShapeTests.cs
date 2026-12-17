// Ask decisions over the Management API: binary and score response details (state as a JSON string,
// confidence from the answer's AdditionalProperties, expected score when the provider gives none).
#pragma warning disable UMBRACOAI_DECISION // Tests the experimental Decision controller
#pragma warning disable MEAI001 // M.E.AI's decision types are experimental

using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.AI;
using Umbraco.AI.Core.Decision;
using Umbraco.AI.Core.Models;
using Umbraco.AI.Core.Profiles;
using Umbraco.AI.Core.Providers.Errors;
using Umbraco.AI.Core.Settings;
using Umbraco.AI.Web.Api.Management.Decision.Controllers;
using Umbraco.AI.Web.Api.Management.Decision.Models;

namespace Umbraco.AI.Tests.Unit.Api.Management.Decision;

// Controller is the real entry point, constructed directly as AskDecisionControllerTests does; the
// Decision service is the mocked collaborator.
public class AskDecisionReworkedShapeTests
{
    private static AskDecisionController CreateController(Mock<IAIDecisionService> decisionService)
    {
        var experimental = new Mock<IAIExperimentalFeatures>();
        experimental.Setup(x => x.IsCapabilityEnabled(AICapability.Decision)).Returns(true);
        return new AskDecisionController(decisionService.Object, new Mock<IAIProfileService>().Object, experimental.Object);
    }

    /// <summary>Answers the only question in whatever request the controller sends.</summary>
    private static Mock<IAIDecisionService> ServiceAnswering(DecisionAnswer answer, Action<DecisionRequest>? capture = null)
    {
        var service = new Mock<IAIDecisionService>();
        service
            .Setup(x => x.GetDecisionAsync(It.IsAny<Action<AIDecisionBuilder>>(), It.IsAny<DecisionRequest>(), It.IsAny<CancellationToken>()))
            .Callback<Action<AIDecisionBuilder>, DecisionRequest, CancellationToken>((_, r, _) => capture?.Invoke(r))
            .ReturnsAsync(new DecisionResponse([answer]) { ModelId = "jev-1.13.0" });
        return service;
    }

    private static AskDecisionRequestModel Binary() => new()
    {
        State = "Buy cheap watches",
        Question = new BinaryDecisionQuestionModel { Instructions = "Is this spam?" },
    };

    private static AskDecisionRequestModel Score() => new()
    {
        Question = new ScoreDecisionQuestionModel
        {
            Instructions = "How good?",
            Levels = [new DecisionScoreLevelModel { Description = "poor" }, new DecisionScoreLevelModel { Description = "ok" }, new DecisionScoreLevelModel { Description = "good" }],
        },
    };

    private static string Json(IActionResult result)
        => JsonSerializer.Serialize<DecisionResponseModel>((DecisionResponseModel)((OkObjectResult)result).Value!);

    #region Happy path

    public class GivenABinaryQuestionWithState
    {
        private readonly IActionResult _result;
        private DecisionRequest? _sent;

        public GivenABinaryQuestionWithState()
        {
            var service = ServiceAnswering(new BinaryDecisionAnswer("ask", 0.97), r => _sent = r);
            _result = CreateController(service).Ask(Binary()).GetAwaiter().GetResult();
        }

        [Fact]
        public void SendsTheStateAsAJsonString()
        {
            _sent!.State!.Value.ValueKind.ShouldBe(JsonValueKind.String);
            _sent.State.Value.GetString().ShouldBe("Buy cheap watches");
        }

        [Fact]
        public void MapsTheTrueProbability()
            => ((BinaryDecisionResponseModel)((OkObjectResult)_result).Value!).TrueProbability.ShouldBe(0.97);

        [Fact]
        public void MapsTheModelId()
            => ((BinaryDecisionResponseModel)((OkObjectResult)_result).Value!).ModelId.ShouldBe("jev-1.13.0");

        [Fact]
        public void SerializesWithoutAConfidence() => Json(_result).ShouldNotContain("\"confidence\"");
    }

    public class GivenAScoreAnswerWithAConfidence
    {
        private readonly IActionResult _result;

        public GivenAScoreAnswerWithAConfidence()
        {
            var service = ServiceAnswering(new ScoreDecisionAnswer("ask", 1.8, [new DecisionProbability("0", 0.05), new DecisionProbability("1", 0.15), new DecisionProbability("2", 0.8)])
            {
                AdditionalProperties = new AdditionalPropertiesDictionary { [AIDecisionAnswerProperties.Confidence] = 0.8 },
            });
            _result = CreateController(service).Ask(Score()).GetAwaiter().GetResult();
        }

        [Fact]
        public void MapsTheScore()
            => ((ScoreDecisionResponseModel)((OkObjectResult)_result).Value!).Score.ShouldBe(1.8);

        [Fact]
        public void MapsTheConfidenceFromTheAnswersProperties()
            => ((ScoreDecisionResponseModel)((OkObjectResult)_result).Value!).Confidence.ShouldBe(0.8);

        [Fact]
        public void KeysProbabilitiesByLevelId()
            => Json(_result).ShouldContain("\"probabilities\":{\"0\":0.05,\"1\":0.15,\"2\":0.8}");
    }

    public class GivenAScoreAnswerWithOnlyADistribution
    {
        private readonly IActionResult _result;

        public GivenAScoreAnswerWithOnlyADistribution()
        {
            var service = ServiceAnswering(new ScoreDecisionAnswer("ask", null, [new DecisionProbability("0", 0), new DecisionProbability("1", 0.5), new DecisionProbability("2", 0.5)]));
            _result = CreateController(service).Ask(Score()).GetAwaiter().GetResult();
        }

        [Fact]
        public void ReportsTheExpectedScore()
            => ((ScoreDecisionResponseModel)((OkObjectResult)_result).Value!).Score.ShouldBe(1.5);

        [Fact]
        public void OmitsTheConfidence() => Json(_result).ShouldNotContain("\"confidence\"");
    }

    public class GivenAConfidenceStoredAsAFloat
    {
        [Fact]
        public void IsMapped()
        {
            var service = ServiceAnswering(new ScoreDecisionAnswer("ask", 1, [new DecisionProbability("0", 0.25), new DecisionProbability("1", 0.5), new DecisionProbability("2", 0.25)])
            {
                AdditionalProperties = new AdditionalPropertiesDictionary { [AIDecisionAnswerProperties.Confidence] = 0.5f },
            });
            var result = CreateController(service).Ask(Score()).GetAwaiter().GetResult();

            ((ScoreDecisionResponseModel)((OkObjectResult)result).Value!).Confidence.ShouldBe(0.5);
        }
    }

    public class GivenAConfidenceStoredAsAJsonElement
    {
        [Fact]
        public void IsMapped()
        {
            var service = ServiceAnswering(new ScoreDecisionAnswer("ask", 1, [new DecisionProbability("0", 0.25), new DecisionProbability("1", 0.5), new DecisionProbability("2", 0.25)])
            {
                AdditionalProperties = new AdditionalPropertiesDictionary { [AIDecisionAnswerProperties.Confidence] = JsonDocument.Parse("0.75").RootElement },
            });
            var result = CreateController(service).Ask(Score()).GetAwaiter().GetResult();

            ((ScoreDecisionResponseModel)((OkObjectResult)result).Value!).Confidence.ShouldBe(0.75);
        }
    }

    public class GivenSomeLevelsWithIdsAndSomeWithout
    {
        private readonly Mock<IAIDecisionService> _service = new();
        private readonly IActionResult _result;

        public GivenSomeLevelsWithIdsAndSomeWithout()
        {
            // Level 0 is called "1" and level 1 has no id: a positional id would clash with it.
            _result = CreateController(_service).Ask(new AskDecisionRequestModel
            {
                Question = new ScoreDecisionQuestionModel
                {
                    Instructions = "How good?",
                    Levels = [new DecisionScoreLevelModel { Id = "1", Description = "poor" }, new DecisionScoreLevelModel { Description = "good" }],
                },
            }).GetAwaiter().GetResult();
        }

        [Fact]
        public void ReturnsBadRequest() => _result.ShouldBeOfType<BadRequestObjectResult>();

        [Fact]
        public void DoesNotCallTheService() => _service.Invocations.ShouldBeEmpty();
    }

    #endregion

    #region Sad path

    public class GivenAnInconsistentProviderAnswer
    {
        [Fact]
        public async Task ReturnsTheProviderErrorProblemDetails()
        {
            var service = new Mock<IAIDecisionService>();
            service
                .Setup(x => x.GetDecisionAsync(It.IsAny<Action<AIDecisionBuilder>>(), It.IsAny<DecisionRequest>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(new AIProviderException(new AIProviderErrorInfo(
                    AIProviderErrorCategory.Unknown, "The provider's answer didn't cover every candidate.", null, "incomplete distribution")));

            var result = await CreateController(service).Ask(Binary());

            ((ProblemDetails)((ObjectResult)result).Value!).Title.ShouldBe("Decision request failed");
        }
    }

    #endregion
}
