// Ask decisions over the Management API: shared mapping, profile resolution and sad paths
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

// Controller is the real entry point, constructed directly as every other Management API
// controller test in this project does; the Decision service is the mocked collaborator.
// Real service signature: Task<DecisionResponse> GetDecisionAsync(Action<AIDecisionBuilder>,
// DecisionRequest, CancellationToken). The controller sends a one-question request and maps the single
// answer. The wire-shape scenarios live in AskDecisionMeaiShapeTests.
public class AskDecisionControllerTests
{
    private static AskDecisionController CreateController(
        Mock<IAIDecisionService> decisionService,
        Mock<IAIProfileService> profileService,
        bool enabled)
    {
        var experimental = new Mock<IAIExperimentalFeatures>();
        experimental.Setup(x => x.IsCapabilityEnabled(AICapability.Decision)).Returns(enabled);
        return new AskDecisionController(decisionService.Object, profileService.Object, experimental.Object);
    }

    private static AIProfile DecisionProfile(Guid id, string alias) => new()
    {
        Id = id, Alias = alias, Name = alias, ConnectionId = Guid.NewGuid(), Capability = AICapability.Decision,
    };

    /// <summary>Mocks GetDecisionAsync to answer the only question in whatever request the controller sends.</summary>
    private static Mock<IAIDecisionService> ServiceAnswering(DecisionAnswer answer, string? modelId = null)
    {
        var service = new Mock<IAIDecisionService>();
        service
            .Setup(x => x.GetDecisionAsync(It.IsAny<Action<AIDecisionBuilder>>(), It.IsAny<DecisionRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DecisionResponse([answer]) { ModelId = modelId });
        return service;
    }

    private static AskDecisionRequestModel Binary(string instructions = "Is this spam?", string? profile = null) => new()
    {
        ProfileIdOrAlias = profile,
        Question = new BinaryDecisionQuestionModel { Instructions = instructions },
    };

    private static AskDecisionRequestModel Choice(params string[] ids) => new()
    {
        Question = new ChoiceDecisionQuestionModel
        {
            Instructions = "Which topic?",
            Candidates = ids.Select(i => new DecisionCandidateModel { Id = i }).ToList(),
        },
    };

    private static AskDecisionRequestModel Score(params string[] levels) => new()
    {
        Question = new ScoreDecisionQuestionModel
        {
            Instructions = "How good?",
            Levels = levels.Select(l => new DecisionScoreLevelModel { Description = l }).ToList(),
        },
    };

    // These two go around the params-array helpers above to represent shapes a well-typed caller
    // couldn't produce but a raw JSON payload still can — `required` only enforces property
    // presence, not a non-null value.
    private static AskDecisionRequestModel ChoiceWithCandidates(IReadOnlyList<DecisionCandidateModel>? candidates) => new()
    {
        Question = new ChoiceDecisionQuestionModel { Instructions = "Which topic?", Candidates = candidates! },
    };

    private static AskDecisionRequestModel ScoreWithLevels(IReadOnlyList<DecisionScoreLevelModel>? levels) => new()
    {
        Question = new ScoreDecisionQuestionModel { Instructions = "How good?", Levels = levels! },
    };

    #region Happy path

    public class GivenABinaryQuestion
    {
        private readonly IActionResult _result;

        public GivenABinaryQuestion()
        {
            var service = ServiceAnswering(new BinaryDecisionAnswer("ask", 0.97), "jev-latest");

            _result = CreateController(service, new Mock<IAIProfileService>(), enabled: true)
                .Ask(Binary()).GetAwaiter().GetResult();
        }

        [Fact]
        public void ReturnsOk() => _result.ShouldBeOfType<OkObjectResult>();

        [Fact]
        public void ReturnsABinaryResponseModel()
            => ((OkObjectResult)_result).Value.ShouldBeOfType<BinaryDecisionResponseModel>();

        [Fact]
        public void SerializesWithTheBinaryDiscriminator()
            => JsonSerializer.Serialize<DecisionResponseModel>((DecisionResponseModel)((OkObjectResult)_result).Value!)
                .ShouldContain("\"$type\":\"binary\"");
    }

    public class GivenAChoiceQuestion
    {
        private readonly IActionResult _result;

        public GivenAChoiceQuestion()
        {
            var service = ServiceAnswering(new ChoiceDecisionAnswer("ask", "seo", [new DecisionProbability("seo", 0.91), new DecisionProbability("other", 0.09)])
            {
                AdditionalProperties = new AdditionalPropertiesDictionary { [AIDecisionAnswerProperties.Confidence] = 0.91 },
            });

            _result = CreateController(service, new Mock<IAIProfileService>(), enabled: true)
                .Ask(Choice("seo", "other")).GetAwaiter().GetResult();
        }

        [Fact]
        public void ReturnsAChoiceResponseModel()
            => ((OkObjectResult)_result).Value.ShouldBeOfType<ChoiceDecisionResponseModel>();

        [Fact]
        public void MapsTheSelectedCandidateId()
            => ((ChoiceDecisionResponseModel)((OkObjectResult)_result).Value!).SelectedCandidateId.ShouldBe("seo");

        [Fact]
        public void MapsTheConfidence()
            => ((ChoiceDecisionResponseModel)((OkObjectResult)_result).Value!).Confidence.ShouldBe(0.91);

        [Fact]
        public void MapsTheProbabilities()
            => ((ChoiceDecisionResponseModel)((OkObjectResult)_result).Value!).Probabilities.Count.ShouldBe(2);
    }

    public class GivenAScoreQuestion
    {
        private readonly IActionResult _result;

        public GivenAScoreQuestion()
        {
            var service = ServiceAnswering(new ScoreDecisionAnswer("ask", 1.8, [new DecisionProbability("0", 0.05), new DecisionProbability("1", 0.15), new DecisionProbability("2", 0.8)]));

            _result = CreateController(service, new Mock<IAIProfileService>(), enabled: true)
                .Ask(Score("poor", "ok", "good")).GetAwaiter().GetResult();
        }

        // Score/Confidence/probabilities-by-index assertions live in AskDecisionReworkedShapeTests.
        [Fact]
        public void ReturnsAScoreResponseModel()
            => ((OkObjectResult)_result).Value.ShouldBeOfType<ScoreDecisionResponseModel>();
    }

    public class GivenAProfileAlias
    {
        private readonly Mock<IAIProfileService> _profileService = new();
        private readonly Guid _profileId = Guid.NewGuid();

        public GivenAProfileAlias()
        {
            _profileService
                .Setup(x => x.GetProfileByAliasAsync("spam-check", It.IsAny<CancellationToken>()))
                .ReturnsAsync(DecisionProfile(_profileId, "spam-check"));

            var service = ServiceAnswering(new BinaryDecisionAnswer("ask", 0.5));

            CreateController(service, _profileService, enabled: true)
                .Ask(Binary(profile: "spam-check")).GetAwaiter().GetResult();
        }

        [Fact]
        public void ResolvesTheAlias()
            => _profileService.Verify(
                x => x.GetProfileByAliasAsync("spam-check", It.IsAny<CancellationToken>()),
                Times.Once);
    }

    #endregion

    #region Sad path

    public class GivenTheFlagIsOff
    {
        private readonly Mock<IAIDecisionService> _service = new();
        private readonly IActionResult _result;

        public GivenTheFlagIsOff()
        {
            // Invalid body on purpose: the flag check must come before validation.
            _result = CreateController(_service, new Mock<IAIProfileService>(), enabled: false)
                .Ask(Binary(instructions: "  ")).GetAwaiter().GetResult();
        }

        [Fact]
        public void ReturnsAnEmptyNotFound() => _result.ShouldBeOfType<NotFoundResult>();

        [Fact]
        public void DoesNotCallTheService()
            => _service.Invocations.ShouldBeEmpty();
    }

    public class GivenAnInvalidQuestion
    {
        public static TheoryData<string, AskDecisionRequestModel> InvalidRequests => new()
        {
            { "blank instructions", Binary(instructions: "  ") },
            { "one choice candidate", Choice("a") },
            { "256 choice candidates", Choice(Enumerable.Range(0, 256).Select(i => $"o{i}").ToArray()) },
            { "duplicate candidate ids", Choice("a", "a") },
            { "blank candidate id", Choice("a", " ") },
            { "one score level", Score("only") },
            { "eleven score levels", Score(Enumerable.Range(0, 11).Select(i => $"l{i}").ToArray()) },
            { "blank score level", Score("low", " ") },
            { "null candidates", ChoiceWithCandidates(null) },
            { "a null candidate entry", ChoiceWithCandidates([new DecisionCandidateModel { Id = "a" }, null!]) },
            { "null levels", ScoreWithLevels(null) },
        };

        [Theory]
        [MemberData(nameof(InvalidRequests))]
        public async Task ReturnsBadRequest(string _, AskDecisionRequestModel request)
            => (await CreateController(new Mock<IAIDecisionService>(), new Mock<IAIProfileService>(), enabled: true)
                .Ask(request)).ShouldBeOfType<BadRequestObjectResult>();

        [Theory]
        [MemberData(nameof(InvalidRequests))]
        public async Task DoesNotCallTheService(string _, AskDecisionRequestModel request)
        {
            var service = new Mock<IAIDecisionService>();
            await CreateController(service, new Mock<IAIProfileService>(), enabled: true).Ask(request);
            service.Invocations.ShouldBeEmpty();
        }
    }

    // These two pin the exact exception System.Text.Json raises for each malformed discriminator shape.
    // Both are format errors an input formatter must translate to a ModelState error (400), never let
    // escape uncaught (500) Umbraco CMS's own
    // NamedSystemTextJsonInputFormatter (wired up for this API via UmbracoAIUmbracoBuilderExtensions.
    // AddJsonOptions + the [JsonOptionsName] on UmbracoAICoreManagementControllerBase) already handles
    // both — it catches JsonException (the .NET default input formatter's own behaviour) and, unlike
    // the stock formatter, also catches NotSupportedException, which is what a *missing* discriminator
    // raises. Do not "fix" this with a JsonConverter on DecisionQuestionModel: combining a custom
    // converter with [JsonPolymorphic]/[JsonDerivedType] on the same type throws
    // "The converter for derived type ... does not support metadata writes or reads" the moment it's
    // exercised, regardless of what the converter's Read/Write actually do.
    public class GivenAnUnknownQuestionType
    {
        [Fact]
        public void FailsToDeserialize() // ASP.NET turns this into a 400 before the action runs
            => Should.Throw<JsonException>(() => JsonSerializer.Deserialize<AskDecisionRequestModel>(
                """{ "question": { "$type": "bogus", "instructions": "x" } }""",
                new JsonSerializerOptions(JsonSerializerDefaults.Web)));
    }

    public class GivenAMissingQuestionType
    {
        [Fact]
        public void FailsToDeserialize() // NamedSystemTextJsonInputFormatter turns this into a 400, not a 500
            => Should.Throw<NotSupportedException>(() => JsonSerializer.Deserialize<AskDecisionRequestModel>(
                """{ "question": { "instructions": "x" } }""",
                new JsonSerializerOptions(JsonSerializerDefaults.Web)));
    }

    public class GivenAProfileThatDoesNotExist
    {
        [Fact]
        public async Task ReturnsNotFoundProblemDetails()
        {
            var profileService = new Mock<IAIProfileService>();
            profileService
                .Setup(x => x.GetProfileByAliasAsync("missing", It.IsAny<CancellationToken>()))
                .ReturnsAsync((AIProfile?)null);

            var result = await CreateController(new Mock<IAIDecisionService>(), profileService, enabled: true)
                .Ask(Binary(profile: "missing"));

            result.ShouldBeOfType<NotFoundObjectResult>();
        }
    }

    public class GivenAProfileIdThatDoesNotExist
    {
        [Fact]
        public async Task ReturnsNotFoundAndNeverCallsTheService()
        {
            var profileId = Guid.NewGuid();
            var profileService = new Mock<IAIProfileService>();
            profileService
                .Setup(x => x.GetProfileAsync(profileId, It.IsAny<CancellationToken>()))
                .ReturnsAsync((AIProfile?)null);
            var service = new Mock<IAIDecisionService>();

            var result = await CreateController(service, profileService, enabled: true)
                .Ask(Binary(profile: profileId.ToString()));

            result.ShouldBeOfType<NotFoundObjectResult>();
            service.Verify(
                x => x.GetDecisionAsync(
                    It.IsAny<Action<AIDecisionBuilder>>(), It.IsAny<DecisionRequest>(), It.IsAny<CancellationToken>()),
                Times.Never);
        }
    }

    public class GivenANonDecisionProfile
    {
        [Fact]
        public async Task ReturnsBadRequest()
        {
            var profileService = new Mock<IAIProfileService>();
            profileService
                .Setup(x => x.GetProfileByAliasAsync("chat", It.IsAny<CancellationToken>()))
                .ReturnsAsync(new AIProfile
                {
                    Id = Guid.NewGuid(), Alias = "chat", Name = "Chat", ConnectionId = Guid.NewGuid(),
                    Capability = AICapability.Chat,
                });
            var service = new Mock<IAIDecisionService>();
            service
                .Setup(x => x.GetDecisionAsync(
                    It.IsAny<Action<AIDecisionBuilder>>(), It.IsAny<DecisionRequest>(), It.IsAny<CancellationToken>()))
                // Real AIDecisionService.EnsureProfileSupportsDecision message (uses profile.Name, not alias).
                .ThrowsAsync(new InvalidOperationException("The profile 'Chat' does not support decision capability."));

            var result = await CreateController(service, profileService, enabled: true).Ask(Binary(profile: "chat"));

            result.ShouldBeOfType<BadRequestObjectResult>();
        }
    }

    public class GivenNoDefaultDecisionProfile
    {
        private readonly IActionResult _result;

        public GivenNoDefaultDecisionProfile()
        {
            var service = new Mock<IAIDecisionService>();
            service
                .Setup(x => x.GetDecisionAsync(
                    It.IsAny<Action<AIDecisionBuilder>>(), It.IsAny<DecisionRequest>(), It.IsAny<CancellationToken>()))
                // Real AIProfileService.GetDefaultProfileAsync message for an unconfigured Decision default.
                .ThrowsAsync(new InvalidOperationException("Default Decision profile is not configured."));

            _result = CreateController(service, new Mock<IAIProfileService>(), enabled: true)
                .Ask(Binary()).GetAwaiter().GetResult();
        }

        [Fact]
        public void ReturnsBadRequest() => _result.ShouldBeOfType<BadRequestObjectResult>();

        [Fact]
        public void NamesTheMissingDefault()
            => ((ProblemDetails)((BadRequestObjectResult)_result).Value!).Detail!
                .ShouldContain("Default Decision profile", Case.Insensitive);
    }

    public class GivenTheProviderRejectsTheQuestion
    {
        [Fact]
        public async Task ReturnsBadRequest()
        {
            var service = new Mock<IAIDecisionService>();
            service
                .Setup(x => x.GetDecisionAsync(
                    It.IsAny<Action<AIDecisionBuilder>>(), It.IsAny<DecisionRequest>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(new AIProviderException(new AIProviderErrorInfo(
                    AIProviderErrorCategory.InvalidRequest, "The question was rejected.", "422", "validation error")));

            var result = await CreateController(service, new Mock<IAIProfileService>(), enabled: true).Ask(Binary());

            result.ShouldBeOfType<BadRequestObjectResult>();
        }
    }

    #endregion
}
