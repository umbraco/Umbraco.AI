using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Json.Schema;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Umbraco.AI.Automate.Helpers;
using Umbraco.AI.Automate.Media;
using Umbraco.AI.Core.Decision;
using Umbraco.AI.Core.Media;
using Umbraco.AI.Core.Models;
using Umbraco.AI.Core.Settings;
using Umbraco.Automate.Core.Actions;
using Umbraco.Automate.Core.Security;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Core.Services;

#pragma warning disable UMBRACOAI_DECISION // Decision capability is experimental
#pragma warning disable MEAI001 // M.E.AI's decision types are experimental

namespace Umbraco.AI.Automate.Actions;

/// <summary>
/// An Automate action that asks several questions about the same content against an AI decision
/// profile in a single call, so later steps can branch on each answer (e.g. feeding an If or
/// Switch step per question alias). Unlike the three single-question actions, the questions
/// themselves aren't bindable — only <see cref="AskDecisionsSettings.Context"/> is.
/// </summary>
[Action(UmbracoAIAutomateConstants.ActionTypes.AskDecisions, "Ask Questions",
    Description = "Asks several questions about the same content against an AI decision profile, in a single call.",
    Group = "AI",
    Icon = "icon-speed-gauge")]
public sealed class AskDecisionsAction : DynamicOutputActionBase<AskDecisionsSettings>
{
    private const int MinQuestions = 1;
    private const int MaxQuestions = 20;

    private static readonly Regex AliasPattern = new("^[A-Za-z][A-Za-z0-9_]*$", RegexOptions.Compiled);

    private readonly IAIDecisionService _decisionService;
    private readonly IAIExperimentalFeatures _experimentalFeatures;
    private readonly AIMediaAttachmentResolver _imageResolver;
    private readonly ILogger<AskDecisionsAction> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="AskDecisionsAction"/> class.
    /// </summary>
    [Obsolete("Use the constructor that accepts an IMediaService, IAIUmbracoMediaResolver and IAutomationActionAuthorizer so images can be sent. Will be removed in v21.")]
    public AskDecisionsAction(
        ActionInfrastructure infrastructure,
        IAIDecisionService decisionService,
        IAIExperimentalFeatures experimentalFeatures,
        ILogger<AskDecisionsAction> logger)
        : this(
            infrastructure,
            decisionService,
            experimentalFeatures,
            StaticServiceProvider.Instance.GetRequiredService<IMediaService>(),
            StaticServiceProvider.Instance.GetRequiredService<IAIUmbracoMediaResolver>(),
            StaticServiceProvider.Instance.GetRequiredService<IAutomationActionAuthorizer>(),
            logger)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="AskDecisionsAction"/> class.
    /// </summary>
    /// <remarks>
    /// Marked as the activation constructor so <c>ActivatorUtilities</c> doesn't find the
    /// obsolete overload ambiguous.
    /// </remarks>
    [ActivatorUtilitiesConstructor]
    public AskDecisionsAction(
        ActionInfrastructure infrastructure,
        IAIDecisionService decisionService,
        IAIExperimentalFeatures experimentalFeatures,
        IMediaService mediaService,
        IAIUmbracoMediaResolver mediaResolver,
        IAutomationActionAuthorizer authorizer,
        ILogger<AskDecisionsAction> logger)
        : base(infrastructure)
    {
        _decisionService = decisionService;
        _experimentalFeatures = experimentalFeatures;
        _imageResolver = new AIMediaAttachmentResolver(mediaService, mediaResolver, authorizer);
        _logger = logger;
    }

    /// <inheritdoc />
    public override async Task<ActionResult> ExecuteAsync(ActionContext context, CancellationToken cancellationToken)
    {
        // Flag off at run time (e.g. flipped without a restart): refuse before any provider
        // call, even though the action is also excluded from discovery at compose time when
        // the flag is off at startup.
        if (!_experimentalFeatures.IsCapabilityEnabled(AICapability.Decision))
        {
            return ActionResult.Failed(
                new InvalidOperationException("Decision is disabled."),
                StepRunErrorCategory.Validation);
        }

        var settings = context.GetSettings<AskDecisionsSettings>();

        var validationError = ValidateQuestions(settings.Questions);
        if (validationError is not null)
        {
            return ActionResult.Failed(
                new ArgumentException(validationError, nameof(settings.Questions)),
                StepRunErrorCategory.Validation);
        }

        // Images resolve before any provider call, so a bad reference fails the step up front.
        var (images, imageFailure) = await _imageResolver.ResolveAsync(settings.Images, imagesOnly: true, cancellationToken);
        if (imageFailure is not null)
        {
            return imageFailure;
        }

        _logger.LogInformation(
            "Automation {AutomationId} / Run {RunId}: Asking {QuestionCount} decision question(s)",
            context.AutomationId, context.RunId, settings.Questions.Count);

        try
        {
            var questions = settings.Questions.Select(MapQuestion).ToList();
            var request = new DecisionRequest(questions) { State = DecisionActionMapping.ToState(settings.Context), Contents = [.. images] };

            var response = await _decisionService.GetDecisionAsync(
                configure: b =>
                {
                    b.WithAlias("automate-ask-decisions");

                    if (settings.ProfileId.HasValue && settings.ProfileId.Value != Guid.Empty)
                    {
                        b.WithProfile(settings.ProfileId.Value);
                    }
                },
                request: request,
                cancellationToken: cancellationToken);

            var unansweredReasons = UnansweredReasons(settings.Questions, response);
            if (unansweredReasons.Count == settings.Questions.Count)
            {
                return ActionResult.Failed(
                    new InvalidOperationException(
                        $"The AI could not answer any question ({string.Join(", ", unansweredReasons)})."),
                    StepRunErrorCategory.Validation);
            }

            return Success(BuildOutput(settings.Questions, questions, response));
        }
        catch (ArgumentException ex)
        {
            // Thrown by Core's validation or M.E.AI's question types (e.g. fewer than 2 choice options).
            return ActionResult.Failed(ex, StepRunErrorCategory.Validation);
        }
        catch (InvalidOperationException ex)
        {
            // Thrown by IAIDecisionService when no default Decision profile resolves, or the
            // configured profile isn't a Decision profile.
            return ActionResult.Failed(ex, StepRunErrorCategory.Validation);
        }
        catch (OperationCanceledException ex)
        {
            return ActionResult.Failed(ex, StepRunErrorCategory.Cancelled);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "Automation {AutomationId} / Run {RunId}: Ask questions decision failed",
                context.AutomationId, context.RunId);
            return ActionResult.Failed(ex, StepErrorCategoryMapping.FromException(ex));
        }
    }

    /// <summary>
    /// Resolves the output schema from the configured questions, one object property per alias
    /// describing that question's kind's fields, so the binding UI lists
    /// <c>refund.answer</c>/<c>category.choice</c>/etc. Returns <see langword="null"/> when no
    /// question has a usable alias and kind yet (e.g. settings not configured).
    /// </summary>
    protected override Task<JsonSchema?> GetOutputSchemaAsync(
        AskDecisionsSettings? settings,
        CancellationToken cancellationToken = default)
    {
        if (settings?.Questions is not { Count: > 0 } questions)
        {
            return Task.FromResult<JsonSchema?>(null);
        }

        var properties = new JsonObject();
        foreach (var question in questions)
        {
            if (question is null || string.IsNullOrWhiteSpace(question.Alias) || !AliasPattern.IsMatch(question.Alias))
            {
                continue;
            }

            var fieldSchema = QuestionOutputSchema(question);
            if (fieldSchema is not null)
            {
                properties[question.Alias] = fieldSchema;
            }
        }

        if (properties.Count == 0)
        {
            return Task.FromResult<JsonSchema?>(null);
        }

        var schema = new JsonObject { ["type"] = "object", ["properties"] = properties };
        return Task.FromResult<JsonSchema?>(JsonSchema.FromText(schema.ToJsonString()));
    }

    /// <summary>
    /// A nullable number field, matching how the single-question actions' own static output
    /// schemas render a nullable <c>double?</c> property (e.g. <c>AskChoiceDecisionOutput.Confidence</c>)
    /// via <c>Json.Schema.Generation</c>'s reflection-based builder: <c>{ "type": ["number", "null"] }</c>,
    /// not a plain <c>"number"</c>.
    /// </summary>
    private static JsonObject NullableNumberField() => NullableField("number");

    /// <summary>A field that is empty when its question went unanswered: <c>{ "type": [type, "null"] }</c>.</summary>
    private static JsonObject NullableField(string type) => new() { ["type"] = new JsonArray(type, "null") };

    /// <summary>
    /// Builds the output object schema for a single question's kind, or <see langword="null"/>
    /// for an unrecognized kind. The caller already filters out questions with no usable alias.
    /// </summary>
    private static JsonObject? QuestionOutputSchema(AskDecisionsQuestion question) => question.Kind switch
    {
        "binary" => new JsonObject
        {
            ["type"] = "object",
            ["properties"] = new JsonObject
            {
                ["answered"] = new JsonObject { ["type"] = "boolean" },
                ["answer"] = NullableField("boolean"),
                ["probability"] = NullableNumberField(),
            },
        },
        "choice" => new JsonObject
        {
            ["type"] = "object",
            ["properties"] = new JsonObject
            {
                ["answered"] = new JsonObject { ["type"] = "boolean" },
                ["choice"] = NullableField("string"),
                ["confidence"] = NullableNumberField(),
            },
        },
        "score" => new JsonObject
        {
            ["type"] = "object",
            ["properties"] = new JsonObject
            {
                ["answered"] = new JsonObject { ["type"] = "boolean" },
                ["score"] = NullableNumberField(),
                ["level"] = NullableField("string"),
                ["confidence"] = NullableNumberField(),
            },
        },
        _ => null,
    };

    /// <summary>
    /// Validates <paramref name="questions"/>' batch shape before any provider call: 1 to 20
    /// entries, every alias non-blank/unique/shaped like an identifier, every kind recognized,
    /// and every binary question's threshold within 0.0 to 1.0. Per-kind bounds (choice option
    /// count, score level count) are Automate-agnostic Decision rules, so they're left to Core's
    /// Decision validator (<c>DecisionRequest</c>'s single
    /// source of truth) rather than duplicated here — its <see cref="ArgumentException"/> is
    /// caught in <see cref="ExecuteAsync"/> and mapped to <see cref="StepRunErrorCategory.Validation"/>,
    /// the same way <c>AskChoiceDecisionAction</c> relies on it for its own 2..255 check.
    /// </summary>
    /// <returns>A description of the first rule broken, or <see langword="null"/> when valid.</returns>
    private static string? ValidateQuestions(IReadOnlyList<AskDecisionsQuestion>? questions)
    {
        if (questions is null || questions.Count is < MinQuestions or > MaxQuestions)
        {
            return $"Questions must contain between {MinQuestions} and {MaxQuestions} entries.";
        }

        var seenAliases = new HashSet<string>(StringComparer.Ordinal);
        foreach (var question in questions)
        {
            if (question is null)
            {
                return "Questions must not contain null entries.";
            }

            if (string.IsNullOrWhiteSpace(question.Alias) || !AliasPattern.IsMatch(question.Alias))
            {
                return $"Question alias '{question.Alias}' must start with a letter and contain only letters, digits, or underscores.";
            }

            if (!seenAliases.Add(question.Alias))
            {
                return $"Duplicate question alias '{question.Alias}'.";
            }

            if (question.Kind is not ("binary" or "choice" or "score"))
            {
                return $"Unknown question kind '{question.Kind}' for alias '{question.Alias}'.";
            }

            if (question.Kind == "binary" && (double.IsNaN(question.Threshold) || question.Threshold is < 0.0 or > 1.0))
            {
                return $"Threshold for '{question.Alias}' must be between 0.0 and 1.0.";
            }
        }

        return null;
    }

    /// <summary>
    /// Maps a flat <see cref="AskDecisionsQuestion"/> to the M.E.AI question its
    /// <see cref="AskDecisionsQuestion.Kind"/> calls for, with the alias as its id.
    /// <see cref="ValidateQuestions"/> already rejected unrecognized kinds, so anything other than
    /// <c>"choice"</c>/<c>"score"</c> reaching here is <c>"binary"</c>. Entry counts and duplicate
    /// ids are checked downstream, by Core's Decision validator.
    /// </summary>
    private static DecisionQuestion MapQuestion(AskDecisionsQuestion question) => question.Kind switch
    {
        "choice" => new ChoiceDecisionQuestion(
            question.Alias,
            DecisionActionMapping.ToCandidates(question.Options),
            question.Instructions),
        "score" => new ScoreDecisionQuestion(
            question.Alias,
            DecisionActionMapping.ToLevels(question.Levels),
            question.Instructions),
        _ => new BinaryDecisionQuestion(
            question.Alias,
            question.Instructions,
            string.IsNullOrWhiteSpace(question.TrueCriteria) ? null : question.TrueCriteria,
            string.IsNullOrWhiteSpace(question.FalseCriteria) ? null : question.FalseCriteria),
    };

    /// <summary>The "alias: reason" of each question the model left unanswered.</summary>
    private static List<string> UnansweredReasons(IReadOnlyList<AskDecisionsQuestion> questions, DecisionResponse response)
        => questions
            .Select(q => (q.Alias, Answer: response.GetAnswer(q.Alias)))
            .Where(x => x.Answer is UnansweredDecisionAnswer)
            .Select(x => $"{x.Alias}: {((UnansweredDecisionAnswer)x.Answer!).Reason?.ToString().ToLowerInvariant() ?? "unknown"}")
            .ToList();

    /// <summary>
    /// Builds the output object, one entry per question keyed by its alias. A question the model left
    /// unanswered outputs <c>answered: false</c> with empty values; the step still succeeds while at least one question was answered.
    /// </summary>
    private static object BuildOutput(
        IReadOnlyList<AskDecisionsQuestion> settingsQuestions,
        IReadOnlyList<DecisionQuestion> questions,
        DecisionResponse response)
    {
        var output = new Dictionary<string, object>(settingsQuestions.Count);
        for (var i = 0; i < settingsQuestions.Count; i++)
        {
            var question = settingsQuestions[i];
            var answer = response.GetAnswer(question.Alias)
                ?? throw new InvalidOperationException($"The AI provider did not answer question '{question.Alias}'.");
            output[question.Alias] = MapAnswer(question, questions[i], answer);
        }

        return output;
    }

    /// <summary>
    /// Maps a single answer to its output shape, matching the kind's fields in
    /// <see cref="QuestionOutputSchema"/>.
    /// </summary>
    private static object MapAnswer(AskDecisionsQuestion question, DecisionQuestion mapped, DecisionAnswer answer) => answer switch
    {
        BinaryDecisionAnswer binary => new
        {
            Answered = true,
            Answer = (bool?)(binary.TrueProbability >= question.Threshold),
            Probability = (double?)binary.TrueProbability,
        },
        ChoiceDecisionAnswer choice => new
        {
            Answered = true,
            Choice = choice.SelectedCandidateId,
            Confidence = AIDecisionAnswerProperties.ReadConfidence(answer),
        },
        ScoreDecisionAnswer score => ScoreOutput(question, (ScoreDecisionQuestion)mapped, score),
        UnansweredDecisionAnswer unanswered => UnansweredOutput(question, unanswered),
        _ => throw new InvalidOperationException(
            $"Unexpected answer type '{answer.GetType().Name}' for question '{question.Alias}'."),
    };

    private static object ScoreOutput(AskDecisionsQuestion question, ScoreDecisionQuestion mapped, ScoreDecisionAnswer answer)
    {
        var score = DecisionActionMapping.ScoreOf(answer, mapped);
        return new
        {
            Answered = true,
            Score = (double?)score,
            Level = DecisionActionMapping.NearestLevelLabel(question.Levels, score),
            Confidence = AIDecisionAnswerProperties.ReadConfidence(answer),
        };
    }

    private static object UnansweredOutput(AskDecisionsQuestion question, UnansweredDecisionAnswer _) => question.Kind switch
    {
        "choice" => new { Answered = false, Choice = (string?)null, Confidence = (double?)null },
        "score" => new { Answered = false, Score = (double?)null, Level = (string?)null, Confidence = (double?)null },
        _ => new { Answered = false, Answer = (bool?)null, Probability = (double?)null },
    };
}
