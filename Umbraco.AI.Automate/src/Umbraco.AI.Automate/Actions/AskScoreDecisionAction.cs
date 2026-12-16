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
/// An Automate action that asks the AI to score against labelled levels using an AI decision
/// profile, so an automation can branch on the resulting label (e.g. feeding a Switch step).
/// </summary>
[Action(UmbracoAIAutomateConstants.ActionTypes.AskScoreDecision, "Ask Score",
    Description = "Asks the AI to score against labelled levels using an AI decision profile.",
    Group = "AI",
    Icon = "icon-speed-gauge")]
public sealed class AskScoreDecisionAction : ActionBase<AskScoreDecisionSettings, AskScoreDecisionOutput>
{
    private const string QuestionId = "question";

    private readonly IAIDecisionService _decisionService;
    private readonly IAIExperimentalFeatures _experimentalFeatures;
    private readonly AIMediaAttachmentResolver _imageResolver;
    private readonly ILogger<AskScoreDecisionAction> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="AskScoreDecisionAction"/> class.
    /// </summary>
    [Obsolete("Use the constructor that accepts an IMediaService, IAIUmbracoMediaResolver and IAutomationActionAuthorizer so images can be sent. Will be removed in v21.")]
    public AskScoreDecisionAction(
        ActionInfrastructure infrastructure,
        IAIDecisionService decisionService,
        IAIExperimentalFeatures experimentalFeatures,
        ILogger<AskScoreDecisionAction> logger)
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
    /// Initializes a new instance of the <see cref="AskScoreDecisionAction"/> class.
    /// </summary>
    /// <remarks>
    /// Marked as the activation constructor so <c>ActivatorUtilities</c> doesn't find the
    /// obsolete overload ambiguous.
    /// </remarks>
    [ActivatorUtilitiesConstructor]
    public AskScoreDecisionAction(
        ActionInfrastructure infrastructure,
        IAIDecisionService decisionService,
        IAIExperimentalFeatures experimentalFeatures,
        IMediaService mediaService,
        IAIUmbracoMediaResolver mediaResolver,
        IAutomationActionAuthorizer authorizer,
        ILogger<AskScoreDecisionAction> logger)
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

        var settings = context.GetSettings<AskScoreDecisionSettings>();

        // Images resolve before any provider call, so a bad reference fails the step up front.
        var (images, imageFailure) = await _imageResolver.ResolveAsync(settings.Images, imagesOnly: true, cancellationToken);
        if (imageFailure is not null)
        {
            return imageFailure;
        }

        _logger.LogInformation(
            "Automation {AutomationId} / Run {RunId}: Asking score decision",
            context.AutomationId, context.RunId);

        try
        {
            var question = new ScoreDecisionQuestion(
                QuestionId,
                DecisionActionMapping.ToLevels(settings.Levels),
                settings.Instructions);

            var response = await _decisionService.GetDecisionAsync(
                configure: b =>
                {
                    b.WithAlias("automate-ask-score-decision");

                    if (settings.ProfileId.HasValue && settings.ProfileId.Value != Guid.Empty)
                    {
                        b.WithProfile(settings.ProfileId.Value);
                    }
                },
                request: new DecisionRequest([question]) { State = DecisionActionMapping.ToState(settings.Context), Contents = [.. images] },
                cancellationToken: cancellationToken);

            return response.GetAnswer(QuestionId) switch
            {
                ScoreDecisionAnswer answer => ScoreSuccess(answer, question, settings.Levels),
                UnansweredDecisionAnswer unanswered => DecisionActionMapping.UnansweredFailure(settings.Instructions, unanswered),
                _ => throw new InvalidOperationException("The AI provider did not answer the question."),
            };
        }
        catch (ArgumentException ex)
        {
            // Thrown by Core's validation or M.E.AI's question types (e.g. fewer than 2 levels).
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
                "Automation {AutomationId} / Run {RunId}: Ask score decision failed",
                context.AutomationId, context.RunId);
            return ActionResult.Failed(ex, StepErrorCategoryMapping.FromException(ex));
        }
    }

    private ActionResult ScoreSuccess(ScoreDecisionAnswer answer, ScoreDecisionQuestion question, IReadOnlyList<string>? labels)
    {
        var score = DecisionActionMapping.ScoreOf(answer, question);
        return Success(new AskScoreDecisionOutput
        {
            Score = score,
            Level = DecisionActionMapping.NearestLevelLabel(labels, score),
            Confidence = AIDecisionAnswerProperties.ReadConfidence(answer),
        });
    }
}
