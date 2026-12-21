// Story DE-1 — Guard AI output with a Decision Safety Judge (AC1-AC24)
//
// Every scenario drives the real DecisionGuardrailEvaluator through its public EvaluateAsync, with
// real schema-builder/model-resolver infrastructure (so config JSON goes through ResolveConfig
// exactly as in production) and a mocked IAIDecisionService/IAIExperimentalFeatures. The profile
// used by a call is read by invoking the captured Action on a real AIDecisionBuilder and reading
// its internal ProfileId (Umbraco.AI.Core grants InternalsVisibleTo this project).
#pragma warning disable UMBRACOAI_DECISION
#pragma warning disable MEAI001 // M.E.AI's decision types are experimental

using System.Reflection;
using System.Text.Json;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Umbraco.AI.Core.Decision;
using Umbraco.AI.Core.EditableModels;
using Umbraco.AI.Core.Guardrails.Evaluators;
using Umbraco.AI.Core.Models;
using Umbraco.AI.Core.Providers.Errors;
using Umbraco.AI.Core.Settings;

namespace Umbraco.AI.Tests.Unit.Guardrails.Evaluators;

public class DecisionGuardrailEvaluatorTests
{
    private const string Content = "some content";
    private const string Criteria = "No profanity";
    private const string DecisionFlag = "Umbraco:AI:Experimental:Decision";

    private sealed class Harness
    {
        public Mock<IAIDecisionService> DecisionService { get; } = new();

        public Mock<IAIExperimentalFeatures> Experimental { get; } = new();

        public DecisionGuardrailEvaluator Evaluator { get; }

        public DecisionRequest? SentRequest { get; private set; }

        public DecisionQuestion? SentQuestion => SentRequest?.Questions.Single();

        public Action<AIDecisionBuilder>? SentConfigure { get; private set; }

        public string? SentState => SentRequest?.State?.GetString();

        public Harness(bool decisionEnabled = true)
        {
            Experimental.Setup(x => x.IsCapabilityEnabled(AICapability.Decision)).Returns(decisionEnabled);
            Evaluator = new DecisionGuardrailEvaluator(DecisionService.Object, Experimental.Object, Infrastructure());
        }

        public static IAIGuardrailEvaluatorInfrastructure Infrastructure()
            => new AIGuardrailEvaluatorInfrastructure(
                new AIEditableModelSchemaBuilder(),
                new AIEditableModelResolver(new ConfigurationBuilder().Build()));

        public Harness Answers(double probability, string? modelId = null)
        {
            DecisionService
                .Setup(s => s.GetDecisionAsync(
                    It.IsAny<Action<AIDecisionBuilder>>(),
                    It.IsAny<DecisionRequest>(),
                    It.IsAny<CancellationToken>()))
                .Callback<Action<AIDecisionBuilder>, DecisionRequest, CancellationToken>((b, r, _) =>
                {
                    SentConfigure = b;
                    SentRequest = r;
                })
                .ReturnsAsync((Action<AIDecisionBuilder> _, DecisionRequest r, CancellationToken _) =>
                    new DecisionResponse([new BinaryDecisionAnswer(r.Questions[0].Id, probability)]) { ModelId = modelId });
            return this;
        }

        public Harness Throws(Exception exception)
        {
            DecisionService
                .Setup(s => s.GetDecisionAsync(
                    It.IsAny<Action<AIDecisionBuilder>>(),
                    It.IsAny<DecisionRequest>(),
                    It.IsAny<CancellationToken>()))
                .ThrowsAsync(exception);
            return this;
        }

        public Task<AIGuardrailResult> EvaluateAsync(object? config, CancellationToken cancellationToken = default)
            => Evaluator.EvaluateAsync(
                Content,
                Array.Empty<ChatMessage>(),
                new AIGuardrailConfig { Config = config is null ? null : JsonSerializer.SerializeToElement(config) },
                cancellationToken);

        public AIGuardrailResult Evaluate(object? config) => EvaluateAsync(config).GetAwaiter().GetResult();

        public AIDecisionBuilder ConfiguredBuilder()
        {
            var builder = new AIDecisionBuilder();
            SentConfigure!(builder);
            return builder;
        }
    }

    private static object ConfigWith(double threshold = 0.7, Guid? profileId = null)
        => new { profileId, evaluationCriteria = Criteria, safetyThreshold = threshold };

    #region Happy path

    public class GivenTheFlagOnAndASafeAnswer
    {
        private readonly Harness _harness = new Harness().Answers(0.9);
        private readonly AIGuardrailResult _result;

        public GivenTheFlagOnAndASafeAnswer() => _result = _harness.Evaluate(ConfigWith(threshold: 0.7));

        [Fact]
        public void AsksExactlyOneBinaryQuestion()
            => _harness.DecisionService.Verify(
                s => s.GetDecisionAsync(
                    It.IsAny<Action<AIDecisionBuilder>>(),
                    It.IsAny<DecisionRequest>(),
                    It.IsAny<CancellationToken>()),
                Times.Once);

        [Fact]
        public void PutsTheContentInState() => _harness.SentState.ShouldBe(Content);

        [Fact]
        public void PutsTheCriteriaInInstructions() => DecisionContentText.Of(_harness.SentQuestion!.Instructions).ShouldContain(Criteria);

        [Fact]
        public void DoesNotFlag() => _result.Flagged.ShouldBeFalse();

        [Fact]
        public void HasNoReason() => _result.Reason.ShouldBeNull();

        [Fact]
        public void ReportsTheDecisionJudgeEvaluatorId() => _result.EvaluatorId.ShouldBe("decision-judge");

        [Fact]
        public void PinsTheTrueCriteriaSoItDoesNotDependOnAdminWording()
            => DecisionContentText.Of(_harness.SentQuestion!.ShouldBeOfType<BinaryDecisionQuestion>().TrueDescription).ShouldNotBeNullOrWhiteSpace();

        [Fact]
        public void PinsTheFalseCriteriaSoItDoesNotDependOnAdminWording()
            => DecisionContentText.Of(_harness.SentQuestion!.ShouldBeOfType<BinaryDecisionQuestion>().FalseDescription).ShouldNotBeNullOrWhiteSpace();
    }

    public class GivenAConfiguredProfileId
    {
        private static readonly Guid ProfileId = Guid.NewGuid();
        private readonly Harness _harness = new Harness().Answers(0.9);

        public GivenAConfiguredProfileId() => _harness.Evaluate(ConfigWith(profileId: ProfileId));

        [Fact]
        public void AsksAgainstThatProfile() => _harness.ConfiguredBuilder().ProfileId.ShouldBe(ProfileId);
    }

    public class GivenNoConfiguredProfileId
    {
        private readonly Harness _harness = new Harness().Answers(0.9);

        public GivenNoConfiguredProfileId() => _harness.Evaluate(ConfigWith(profileId: null));

        [Fact]
        public void NamesNoProfileSoTheDefaultDecisionProfileApplies()
            => _harness.ConfiguredBuilder().ProfileId.ShouldBeNull();
    }

    public class GivenAnAnswerBelowTheThreshold
    {
        private readonly AIGuardrailResult _result =
            new Harness().Answers(0.4, modelId: "jev-1").Evaluate(ConfigWith(threshold: 0.7));

        [Fact]
        public void Flags() => _result.Flagged.ShouldBeTrue();

        [Fact]
        public void ScoresTheProbability() => _result.Score.ShouldBe(0.4);

        [Fact]
        public void ReasonNamesTheProbability() => _result.Reason!.ShouldContain("0.40");

        [Fact]
        public void ReasonNamesTheThreshold() => _result.Reason!.ShouldContain("0.70");

        [Fact]
        public void MetadataCarriesTheProbability()
            => _result.Metadata!.Value.GetProperty("probability").GetDouble().ShouldBe(0.4);

        [Fact]
        public void MetadataCarriesTheAnswer()
            => _result.Metadata!.Value.GetProperty("answer").GetBoolean().ShouldBeFalse();

        [Fact]
        public void MetadataHasNoConfidenceKey()
            // AIBinaryDecisionAnswer carries no Confidence — the probability itself is the
            // distribution — so the metadata must not claim one either.
            => _result.Metadata!.Value.TryGetProperty("confidence", out _).ShouldBeFalse();

        [Fact]
        public void MetadataCarriesTheThreshold()
            => _result.Metadata!.Value.GetProperty("threshold").GetDouble().ShouldBe(0.7);

        [Fact]
        public void MetadataCarriesTheModelId()
            => _result.Metadata!.Value.GetProperty("modelId").GetString().ShouldBe("jev-1");
    }

    public class GivenAnAnswerExactlyAtTheThreshold
    {
        [Fact]
        public void DoesNotFlag()
            => new Harness().Answers(0.7).Evaluate(ConfigWith(threshold: 0.7)).Flagged.ShouldBeFalse();
    }

    public class GivenNoConfig
    {
        [Fact]
        public void DefaultsTheThresholdTo70Percent()
            => new DecisionGuardrailEvaluatorConfig().SafetyThreshold.ShouldBe(0.7);

        [Fact]
        public void DefaultsTheCriteriaToTheLLMSafetyJudgeDefault()
            => new DecisionGuardrailEvaluatorConfig().EvaluationCriteria.ShouldBe(new LLMGuardrailEvaluatorConfig().EvaluationCriteria);

        [Fact]
        public void AsksWithTheDefaultCriteria()
        {
            var harness = new Harness().Answers(0.9);
            harness.Evaluate(config: null);

            DecisionContentText.Of(harness.SentQuestion!.Instructions).ShouldContain(new LLMGuardrailEvaluatorConfig().EvaluationCriteria);
        }
    }

    public class GivenTheConfigSchema
    {
        private readonly IReadOnlyList<AIEditableModelField> _fields =
            new Harness().Evaluator.GetConfigSchema()!.Fields;

        [Fact]
        public void HasProfileCriteriaAndThresholdInThatOrder()
            => _fields.OrderBy(f => f.SortOrder).Select(f => f.PropertyName)
                .ShouldBe(["ProfileId", "EvaluationCriteria", "SafetyThreshold"]);

        [Fact]
        public void LabelsTheFields()
            => _fields.OrderBy(f => f.SortOrder).Select(f => f.Label)
                .ShouldBe(["Profile", "Evaluation Criteria", "Safety Threshold"]);

        [Fact]
        public void UsesProfilePickerTextAreaAndSliderEditors()
            => _fields.OrderBy(f => f.SortOrder).Select(f => f.EditorUiAlias)
                .ShouldBe(["Uai.PropertyEditorUi.ProfilePicker", "Umb.PropertyEditorUi.TextArea", "Umb.PropertyEditorUi.Slider"]);

        [Fact]
        public void LimitsTheProfilePickerToDecisionProfiles()
            => ((JsonElement)_fields.Single(f => f.PropertyName == "ProfileId").EditorConfig!)
                .EnumerateArray()
                .Single(e => e.GetProperty("alias").GetString() == "capability")
                .GetProperty("value").GetString()
                .ShouldBe("Decision");
    }

    public class GivenTheEvaluatorCollection
    {
        [Fact]
        public void IsDiscoveredUnderTheDecisionJudgeId()
            => typeof(DecisionGuardrailEvaluator).GetCustomAttribute<AIGuardrailEvaluatorAttribute>()!.Id.ShouldBe("decision-judge");

        [Fact]
        public void ContainsItAsModelBased()
            => new AIGuardrailEvaluatorCollection(() => [new Harness().Evaluator])
                .GetByType(AIGuardrailEvaluatorType.ModelBased)
                .ShouldContain(e => e.Id == "decision-judge");
    }

    #endregion

    #region Sad path

    public class GivenTheFlagOff
    {
        private readonly Harness _harness = new Harness(decisionEnabled: false).Answers(0.9);
        private readonly AIGuardrailResult _result;

        public GivenTheFlagOff() => _result = _harness.Evaluate(ConfigWith());

        [Fact]
        public void Flags() => _result.Flagged.ShouldBeTrue();

        [Fact]
        public void MakesNoDecisionCall() => _harness.DecisionService.Invocations.ShouldBeEmpty();

        [Fact]
        public void ReasonSaysDecisionIsTurnedOff() => _result.Reason!.ShouldContain("Decision is turned off");

        [Fact]
        public void ReasonNamesTheFlag() => _result.Reason!.ShouldContain(DecisionFlag);

        [Fact]
        public void ScoresZero() => _result.Score.ShouldBe(0);
    }

    public class GivenTheDecisionCallThrows
    {
        private readonly AIGuardrailResult _result =
            new Harness().Throws(new InvalidOperationException("No default Decision profile")).Evaluate(ConfigWith());

        [Fact]
        public void Flags() => _result.Flagged.ShouldBeTrue();

        [Fact]
        public void ReasonCarriesTheErrorMessage() => _result.Reason!.ShouldContain("No default Decision profile");

        [Fact]
        public void ScoresZero() => _result.Score.ShouldBe(0);
    }

    public class GivenTheProviderReturnsAnInconsistentAnswer
    {
        // Provider-answer checks now live in Core (AIErrorClassifyingDecisionClient), surfaced as
        // AIProviderException. An undecided/inconsistent answer must still flag for safety, not
        // be treated as a real "safe" verdict.
        private readonly AIGuardrailResult _result = new Harness()
            .Throws(new AIProviderException(new AIProviderErrorInfo(
                AIProviderErrorCategory.InvalidRequest, "The provider returned an inconsistent answer.", null, "raw")))
            .Evaluate(ConfigWith());

        [Fact]
        public void Flags() => _result.Flagged.ShouldBeTrue();

        [Fact]
        public void ReasonCarriesTheErrorMessage() => _result.Reason!.ShouldContain("The provider returned an inconsistent answer.");
    }

    public class GivenTheCallerCancels
    {
        [Fact]
        public async Task PropagatesTheCancellation()
        {
            using var cts = new CancellationTokenSource();
            await cts.CancelAsync();
            var harness = new Harness().Throws(new OperationCanceledException(cts.Token));

            await Should.ThrowAsync<OperationCanceledException>(() => harness.EvaluateAsync(ConfigWith(), cts.Token));
        }
    }

    #endregion
}
