using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Umbraco.AI.Automate.Helpers;
using Umbraco.AI.Core.Decision;
using Umbraco.AI.Core.Models;
using Umbraco.AI.Core.Settings;
using Umbraco.Automate.Core.Actions;

#pragma warning disable UMBRACOAI_DECISION // Decision capability is experimental
#pragma warning disable MEAI001 // M.E.AI's decision types are experimental

namespace Umbraco.AI.Automate.Actions;

/// <summary>
/// An Automate action that asks the AI to pick one of a fixed set of options against an AI
/// decision profile, so an automation can branch on the chosen key (e.g. feeding a Switch step).
/// </summary>
[Action(UmbracoAIAutomateConstants.ActionTypes.AskChoiceDecision, "Ask Pick-One",
    Description = "Asks the AI to pick one of a fixed set of options against an AI decision profile.",
    Group = "AI",
    Icon = "icon-list")]
public sealed class AskChoiceDecisionAction : ActionBase<AskChoiceDecisionSettings, AskChoiceDecisionOutput>
{
    private const string QuestionId = "question";

    private readonly IAIDecisionService _decisionService;
    private readonly IAIExperimentalFeatures _experimentalFeatures;
    private readonly ILogger<AskChoiceDecisionAction> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="AskChoiceDecisionAction"/> class.
    /// </summary>
    public AskChoiceDecisionAction(
        ActionInfrastructure infrastructure,
        IAIDecisionService decisionService,
        IAIExperimentalFeatures experimentalFeatures,
        ILogger<AskChoiceDecisionAction> logger)
        : base(infrastructure)
    {
        _decisionService = decisionService;
        _experimentalFeatures = experimentalFeatures;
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

        var settings = context.GetSettings<AskChoiceDecisionSettings>();

        _logger.LogInformation(
            "Automation {AutomationId} / Run {RunId}: Asking pick-one decision",
            context.AutomationId, context.RunId);

        try
        {
            var question = new ChoiceDecisionQuestion(
                QuestionId,
                DecisionActionMapping.ToCandidates(settings.Options),
                settings.Instructions);

            var response = await _decisionService.GetDecisionAsync(
                configure: b =>
                {
                    b.WithAlias("automate-ask-choice-decision");

                    if (settings.ProfileId.HasValue && settings.ProfileId.Value != Guid.Empty)
                    {
                        b.WithProfile(settings.ProfileId.Value);
                    }
                },
                request: new DecisionRequest([question]) { State = DecisionActionMapping.ToState(settings.Context) },
                cancellationToken: cancellationToken);

            return response.GetAnswer(QuestionId) switch
            {
                ChoiceDecisionAnswer answer => Success(new AskChoiceDecisionOutput
                {
                    Choice = answer.SelectedCandidateId,
                    Confidence = AIDecisionAnswerProperties.ReadConfidence(answer),
                }),
                UnansweredDecisionAnswer unanswered => DecisionActionMapping.UnansweredFailure(settings.Instructions, unanswered),
                _ => throw new InvalidOperationException("The AI provider did not answer the question."),
            };
        }
        catch (ArgumentException ex)
        {
            // Thrown by Core's validation or M.E.AI's question types (e.g. fewer than 2 options).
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
                "Automation {AutomationId} / Run {RunId}: Ask pick-one decision failed",
                context.AutomationId, context.RunId);
            return ActionResult.Failed(ex, StepErrorCategoryMapping.FromException(ex));
        }
    }
}
