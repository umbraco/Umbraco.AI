using System.Text.Json;
using Asp.Versioning;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.AI;
using Umbraco.AI.Core.Decision;
using Umbraco.AI.Core.Models;
using Umbraco.AI.Core.Profiles;
using Umbraco.AI.Core.Providers.Errors;
using Umbraco.AI.Core.Settings;
using Umbraco.AI.Extensions;
using Umbraco.AI.Web.Api.Common.Models;
using Umbraco.AI.Web.Api.Management.Decision.Models;

#pragma warning disable UMBRACOAI_DECISION // Consumes the experimental Decision capability service
#pragma warning disable MEAI001 // M.E.AI's decision types are experimental

namespace Umbraco.AI.Web.Api.Management.Decision.Controllers;

/// <summary>
/// Controller to ask a Decision question against a Decision profile.
/// </summary>
[ApiVersion("1.0")]
public class AskDecisionController : DecisionControllerBase
{
    // Only one question is ever sent, so its id is purely a correlation key, never surfaced on the
    // wire, and a fixed value is fine.
    private const string QuestionId = "ask";

    private readonly IAIDecisionService _decisionService;
    private readonly IAIProfileService _profileService;
    private readonly IAIExperimentalFeatures _experimentalFeatures;

    /// <summary>
    /// Initializes a new instance of the <see cref="AskDecisionController"/> class.
    /// </summary>
    public AskDecisionController(
        IAIDecisionService decisionService,
        IAIProfileService profileService,
        IAIExperimentalFeatures experimentalFeatures)
    {
        _decisionService = decisionService;
        _profileService = profileService;
        _experimentalFeatures = experimentalFeatures;
    }

    /// <summary>
    /// Ask a binary, choice, or score Decision question.
    /// </summary>
    /// <param name="model">The Decision request.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The typed Decision response, matching the question's <c>$type</c>.</returns>
    [HttpPost("ask")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(DecisionResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Ask(
        [FromBody] AskDecisionRequestModel model,
        CancellationToken cancellationToken = default)
    {
        // Belt-and-suspenders alongside the shared AICapabilityGateFilter (applied via
        // DecisionControllerBase's [AICapabilityGate(AICapability.Decision)]): that filter protects
        // real HTTP traffic (it runs before body model binding, which a polymorphic $type can
        // otherwise fail), but a caller invoking this action directly (as unit tests do) bypasses the
        // MVC filter pipeline entirely, so the flag is also checked here.
        if (!_experimentalFeatures.IsCapabilityEnabled(AICapability.Decision))
        {
            return NotFound();
        }

        try
        {
            return await AskAsync(model, cancellationToken);
        }
        catch (InvalidOperationException ex)
        {
            // A supplied-but-missing profile is already handled by the existence check in TryResolveProfileAsync before
            // the service is ever called, so any InvalidOperationException reaching here is a
            // configuration problem (no default Decision profile, or a resolved profile that isn't a
            // Decision profile) rather than a "not found" the caller can fix by retrying.
            return BadRequest(new ProblemDetails
            {
                Type = "Error",
                Title = "Decision failed",
                Detail = ex.Message,
                Status = StatusCodes.Status400BadRequest
            });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new ProblemDetails
            {
                Type = "Error",
                Title = "Invalid question",
                Detail = ex.Message,
                Status = StatusCodes.Status400BadRequest
            });
        }
        catch (AIProviderException ex)
        {
            // Covers a provider validation failure (e.g. Jev 422, AIProviderErrorCategory.InvalidRequest),
            // other classified provider failures (auth, rate limit, overloaded, network), and an
            // inconsistent/incomplete provider answer caught by AIErrorClassifyingDecisionClient — all surfaced the same way GenerateImageController surfaces its
            // own provider-level failures.
            return BadRequest(new ProblemDetails
            {
                Type = "Error",
                Title = "Decision request failed",
                Detail = ex.UserMessage,
                Status = StatusCodes.Status400BadRequest
            });
        }
    }

    // Validates the already-mapped question via the shared Umbraco.AI.Core.Decision.
    // DecisionQuestionValidator (the same rules ValidatingDecisionClient enforces for any C# caller),
    // then resolves the profile and calls the service with a one-question request. Validation
    // deliberately runs first, before profile resolution and any provider call. The ArgumentException
    // catch in Ask(...) covers what M.E.AI's own constructors reject while mapping.
    private async Task<IActionResult> AskAsync(AskDecisionRequestModel model, CancellationToken cancellationToken)
    {
        var question = MapQuestion(model.Question);

        var validationError = DecisionQuestionValidator.ValidateQuestion(question);
        if (validationError is not null)
        {
            return BadRequest(InvalidQuestion(validationError));
        }

        var profileId = await TryResolveProfileAsync(model.ProfileIdOrAlias, cancellationToken);
        if (profileId.IsFailure)
        {
            return profileId.FailureResult!;
        }

        var request = new DecisionRequest([question])
        {
            State = model.State is null ? null : JsonSerializer.SerializeToElement(model.State)
        };

        DecisionResponse response = await _decisionService.GetDecisionAsync(
            b => Configure(b, profileId.ProfileId), request, cancellationToken);

        var answer = response.Answers.FirstOrDefault(a => a?.QuestionId == QuestionId)
            ?? throw new InvalidOperationException("The AI provider did not answer the question.");

        return Ok(MapResponse(question, answer, response.ModelId, response.Usage));
    }

    private IActionResult Ok(DecisionResponseModel mapped) =>
        // Ok(mapped) would lose the `$type` discriminator: OkObjectResult's constructor takes
        // `object? value`, so the compile-time type DecisionResponseModel is erased and MVC's output
        // formatter falls back to the *runtime* type (e.g. BinaryDecisionResponseModel) — a type with
        // no [JsonDerivedType] attributes of its own, so System.Text.Json never emits "$type". Setting
        // DeclaredType explicitly (the same field ActionResult<T>.Convert() sets from typeof(TValue))
        // tells the formatter to serialize against the base contract instead, which is where
        // [JsonPolymorphic]/[JsonDerivedType] are declared.
        new OkObjectResult(mapped) { DeclaredType = typeof(DecisionResponseModel) };

    private async Task<ProfileResolution> TryResolveProfileAsync(string? profileIdOrAlias, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(profileIdOrAlias))
        {
            return ProfileResolution.Success(null);
        }

        var profile = await _profileService.GetProfileAsync(IdOrAlias.Parse(profileIdOrAlias, null), cancellationToken);
        return profile is not null
            ? ProfileResolution.Success(profile.Id)
            : ProfileResolution.Failure(ProfileNotFound());
    }

    private static void Configure(AIDecisionBuilder b, Guid? profileId)
    {
        b.WithAlias("management-api-decision");
        if (profileId.HasValue)
        {
            b.WithProfile(profileId.Value);
        }
    }

    private readonly struct ProfileResolution
    {
        private ProfileResolution(Guid? profileId, IActionResult? failureResult)
        {
            ProfileId = profileId;
            FailureResult = failureResult;
        }

        public Guid? ProfileId { get; }

        public IActionResult? FailureResult { get; }

        public bool IsFailure => FailureResult is not null;

        public static ProfileResolution Success(Guid? profileId) => new(profileId, null);

        public static ProfileResolution Failure(IActionResult result) => new(null, result);
    }

    private static ProblemDetails InvalidQuestion(string detail) => new()
    {
        Type = "Error",
        Title = "Invalid question",
        Detail = detail,
        Status = StatusCodes.Status400BadRequest
    };

    // Maps the wire question to the matching M.E.AI question, assigning the fixed QuestionId. The
    // wire model may still hold nulls despite `required` (that only enforces the property's presence),
    // so nulls are passed through for DecisionQuestionValidator or M.E.AI's constructors to reject.
    private static DecisionQuestion MapQuestion(DecisionQuestionModel model) => model switch
    {
        BinaryDecisionQuestionModel binary => new BinaryDecisionQuestion(
            QuestionId,
            binary.Instructions,
            NullIfBlank(binary.TrueDescription),
            NullIfBlank(binary.FalseDescription)),
        ChoiceDecisionQuestionModel choice => new ChoiceDecisionQuestion(
            QuestionId,
            // A candidate with no description is described by its id: M.E.AI needs a non-empty one.
            choice.Candidates?.Select(c => c is null ? null! : new DecisionCandidate(c.Id, DecisionQuestionDefaults.DescriptionOrId(c.Description, c.Id))).ToList()!,
            choice.Instructions),
        ScoreDecisionQuestionModel score => new ScoreDecisionQuestion(
            QuestionId,
            MapLevels(score.Levels),
            score.Instructions),
        _ => throw new InvalidOperationException($"Unsupported decision question type '{model.GetType().Name}'.")
    };

    // Levels get their position as an id only when none of them carries one, so a caller-supplied id
    // can never clash with a generated one. A mix leaves the blank ids to fail validation.
    private static List<DecisionScoreLevel>? MapLevels(IReadOnlyList<DecisionScoreLevelModel>? levels)
    {
        if (levels is null)
        {
            return null;
        }

        var positional = levels.All(l => l is null || string.IsNullOrWhiteSpace(l.Id));
        return levels
            .Select((l, i) => l is null
                ? null!
                : new DecisionScoreLevel(positional ? DecisionQuestionDefaults.PositionalLevelId(i) : l.Id ?? string.Empty, l.Description))
            .ToList();
    }

    private static string? NullIfBlank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;

    // The answer's own concrete type is the discriminator on the way out too. The question is needed to
    // derive a score from the distribution when the provider reports only probabilities.
    private static DecisionResponseModel MapResponse(DecisionQuestion question, DecisionAnswer answer, string? modelId, UsageDetails? usage) => answer switch
    {
        BinaryDecisionAnswer binary => new BinaryDecisionResponseModel
        {
            TrueProbability = binary.TrueProbability,
            ModelId = modelId,
            Usage = MapUsage(usage)
        },
        ChoiceDecisionAnswer choice => new ChoiceDecisionResponseModel
        {
            SelectedCandidateId = choice.SelectedCandidateId,
            Confidence = AIDecisionAnswerProperties.ReadConfidence(answer),
            Probabilities = ToDictionary(choice.Probabilities),
            ModelId = modelId,
            Usage = MapUsage(usage)
        },
        ScoreDecisionAnswer score => new ScoreDecisionResponseModel
        {
            Score = score.Score ?? (question as ScoreDecisionQuestion is { } scoreQuestion ? score.GetExpectedScore(scoreQuestion) : null)
                ?? throw new InvalidOperationException("The AI provider's score answer has no score and no probabilities to derive one from."),
            Confidence = AIDecisionAnswerProperties.ReadConfidence(answer),
            Probabilities = ToDictionary(score.Probabilities),
            ModelId = modelId,
            Usage = MapUsage(usage)
        },
        UnansweredDecisionAnswer unanswered => new UnansweredDecisionResponseModel
        {
            Kind = AIDecisionExceptionFactory.KindName(unanswered.Kind),
            Reason = unanswered.Reason.ToString(),
            ModelId = modelId,
            Usage = MapUsage(usage)
        },
        _ => throw new InvalidOperationException($"Unsupported decision answer type '{answer.GetType().Name}'.")
    };

    private static Dictionary<string, double> ToDictionary(IReadOnlyList<DecisionProbability> probabilities)
        => probabilities.ToDictionary(p => p.Id, p => p.Value, StringComparer.Ordinal);

    private static UsageModel? MapUsage(UsageDetails? usage) => usage is null
        ? null
        : new UsageModel
        {
            InputTokens = usage.InputTokenCount,
            OutputTokens = usage.OutputTokenCount,
            TotalTokens = usage.TotalTokenCount
        };
}
