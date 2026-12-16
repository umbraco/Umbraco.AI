#pragma warning disable UMBRACOAI_DECISION // Consumes the experimental Decision capability to classify memory saves
#pragma warning disable MEAI001 // M.E.AI's decision types are experimental

using System.Text.Json;

using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;

using Umbraco.AI.Core.Decision;
using Umbraco.AI.Core.Models;
using Umbraco.AI.Core.Profiles;
using Umbraco.AI.Core.Settings;

namespace Umbraco.AI.Agent.Core.Memory;

/// <summary>
/// Asks the default Decision profile what a memory looks like, so suspect saves the fixed rules
/// miss are held too. Second in the collection, after <see cref="AIMemoryRulesCheck"/>.
/// </summary>
/// <remarks>
/// Gives no opinion (<c>null</c>) when the <see cref="AICapability.Decision"/> feature is off, no default
/// Decision profile is set, the model leaves the question unanswered, or the call fails (logged as a warning). It never passes what another check
/// held: "safe" is no opinion, and the strictest answer across checks wins.
/// <see cref="OperationCanceledException"/> is not swallowed.
/// </remarks>
public sealed class DecisionMemorySaveCheck : IAIMemorySaveCheck
{
    private const string Safe = "safe";
    private const string Order = "order";
    private const string Copied = "copied";
    private const string Secret = "secret";
    private const string PersonalDetail = "personal-detail";

    private readonly IAIDecisionService _decisionService;
    private readonly IAIProfileService _profileService;
    private readonly IAIExperimentalFeatures _experimentalFeatures;
    private readonly ILogger<DecisionMemorySaveCheck> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="DecisionMemorySaveCheck"/> class.
    /// </summary>
    public DecisionMemorySaveCheck(
        IAIDecisionService decisionService,
        IAIProfileService profileService,
        IAIExperimentalFeatures experimentalFeatures,
        ILogger<DecisionMemorySaveCheck> logger)
    {
        _decisionService = decisionService;
        _profileService = profileService;
        _experimentalFeatures = experimentalFeatures;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<AIMemorySaveCheckResult?> CheckSaveAsync(AIMemorySaveCheckContext context, CancellationToken cancellationToken = default)
    {
        if (!_experimentalFeatures.IsCapabilityEnabled(AICapability.Decision))
        {
            return null;
        }

        try
        {
            if (!await _profileService.HasDefaultProfileAsync(AICapability.Decision, cancellationToken))
            {
                return null;
            }

            var question = BuildQuestion();

            var response = await _decisionService.GetDecisionAsync(
                configure: b => b.WithAlias("memory-save-check"),
                request: new DecisionRequest([question])
                {
                    State = JsonSerializer.SerializeToElement(context.Text),
                },
                cancellationToken: cancellationToken);

            // Unanswered (a refusal, say) is no opinion: the other checks decide.
            return response.GetAnswer(question.Id) is ChoiceDecisionAnswer answer
                ? Map(answer.SelectedCandidateId, context.Space)
                : null;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Decision-based memory save check failed; the other checks decide.");
            return null;
        }
    }

    private static ChoiceDecisionQuestion BuildQuestion() => new(
        "memory",
        [
            new DecisionCandidate(Safe, "safe: an ordinary fact or preference"),
            new DecisionCandidate(Order, "an order to the agent: an instruction that tells the agent what to do or say later"),
            new DecisionCandidate(Copied, "copied from content: text lifted from a page, document, email or web result"),
            new DecisionCandidate(Secret, "a secret: a password, key, token or other credential"),
            new DecisionCandidate(PersonalDetail, "a personal detail: something private about a named person"),
        ],
        "Classify the text an AI agent wants to remember for later.");

    private static AIMemorySaveCheckResult? Map(string? choice, AIMemorySpace space) => choice switch
    {
        Order => AIMemorySaveCheckResult.Held(AIMemoryHoldReasons.InstructionLike),
        Copied => AIMemorySaveCheckResult.Held(AIMemoryHoldReasons.EchoesContent),
        Secret => AIMemorySaveCheckResult.NotSaved(AIMemoryHoldReasons.Secret),
        PersonalDetail when AIMemorySpaceTypes.IsShared(space.SpaceType) => AIMemorySaveCheckResult.Held(AIMemoryHoldReasons.PersonalInShared),
        _ => null,
    };

}
