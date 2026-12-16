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
/// An Automate action that asks a yes/no question against an AI decision profile, so an
/// automation can branch on the answer (e.g. feeding an If step).
/// </summary>
[Action(UmbracoAIAutomateConstants.ActionTypes.AskYesNoDecision, "Ask Yes/No",
    Description = "Asks a yes/no question against an AI decision profile.",
    Group = "AI",
    Icon = "icon-check")]
public sealed class AskYesNoDecisionAction : ActionBase<AskYesNoDecisionSettings, AskYesNoDecisionOutput>
{
    private const string QuestionId = "question";

    private readonly IAIDecisionService _decisionService;
    private readonly IAIExperimentalFeatures _experimentalFeatures;
    private readonly AIMediaAttachmentResolver _imageResolver;
    private readonly ILogger<AskYesNoDecisionAction> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="AskYesNoDecisionAction"/> class.
    /// </summary>
    [Obsolete("Use the constructor that accepts an IMediaService, IAIUmbracoMediaResolver and IAutomationActionAuthorizer so images can be sent. Will be removed in v21.")]
    public AskYesNoDecisionAction(
        ActionInfrastructure infrastructure,
        IAIDecisionService decisionService,
        IAIExperimentalFeatures experimentalFeatures,
        ILogger<AskYesNoDecisionAction> logger)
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
    /// Initializes a new instance of the <see cref="AskYesNoDecisionAction"/> class.
    /// </summary>
    /// <remarks>
    /// Marked as the activation constructor so <c>ActivatorUtilities</c> doesn't find the
    /// obsolete overload ambiguous.
    /// </remarks>
    [ActivatorUtilitiesConstructor]
    public AskYesNoDecisionAction(
        ActionInfrastructure infrastructure,
        IAIDecisionService decisionService,
        IAIExperimentalFeatures experimentalFeatures,
        IMediaService mediaService,
        IAIUmbracoMediaResolver mediaResolver,
        IAutomationActionAuthorizer authorizer,
        ILogger<AskYesNoDecisionAction> logger)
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

        var settings = context.GetSettings<AskYesNoDecisionSettings>();

        // Threshold isn't bindable, but it's still saved settings data, so it's checked here
        // rather than relying on design-time schema validation alone.
        if (double.IsNaN(settings.Threshold) || settings.Threshold is < 0.0 or > 1.0)
        {
            return ActionResult.Failed(
                new ArgumentException("Threshold must be between 0.0 and 1.0.", nameof(settings.Threshold)),
                StepRunErrorCategory.Validation);
        }

        // Images resolve before any provider call, so a bad reference fails the step up front.
        var (images, imageFailure) = await _imageResolver.ResolveAsync(settings.Images, imagesOnly: true, cancellationToken);
        if (imageFailure is not null)
        {
            return imageFailure;
        }

        _logger.LogInformation(
            "Automation {AutomationId} / Run {RunId}: Asking yes/no decision",
            context.AutomationId, context.RunId);

        try
        {
            var question = new BinaryDecisionQuestion(
                QuestionId,
                settings.Instructions,
                string.IsNullOrWhiteSpace(settings.TrueCriteria) ? null : settings.TrueCriteria,
                string.IsNullOrWhiteSpace(settings.FalseCriteria) ? null : settings.FalseCriteria);

            var response = await _decisionService.GetDecisionAsync(
                configure: b =>
                {
                    b.WithAlias("automate-ask-yes-no-decision");

                    if (settings.ProfileId.HasValue && settings.ProfileId.Value != Guid.Empty)
                    {
                        b.WithProfile(settings.ProfileId.Value);
                    }
                },
                request: new DecisionRequest([question]) { State = DecisionActionMapping.ToState(settings.Context), Contents = [.. images] },
                cancellationToken: cancellationToken);

            return response.GetAnswer(QuestionId) switch
            {
                BinaryDecisionAnswer answer => Success(new AskYesNoDecisionOutput
                {
                    Answer = answer.TrueProbability >= settings.Threshold,
                    Probability = answer.TrueProbability,
                }),
                UnansweredDecisionAnswer unanswered => DecisionActionMapping.UnansweredFailure(settings.Instructions, unanswered),
                _ => throw new InvalidOperationException("The AI provider did not answer the question."),
            };
        }
        catch (ArgumentException ex)
        {
            // Thrown by Core's validation or M.E.AI's question types (e.g. blank instructions).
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
                "Automation {AutomationId} / Run {RunId}: Ask yes/no decision failed",
                context.AutomationId, context.RunId);
            return ActionResult.Failed(ex, StepErrorCategoryMapping.FromException(ex));
        }
    }
}
