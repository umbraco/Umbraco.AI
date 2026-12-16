using Microsoft.Extensions.AI;
using Moq;
using Umbraco.AI.Core.Decision;

#pragma warning disable UMBRACOAI_DECISION // Decision API is experimental; tests exercise it on purpose
#pragma warning disable MEAI001 // M.E.AI's decision types are experimental

namespace Umbraco.AI.Automate.Tests.Unit.Actions;

/// <summary>Setup helpers for mocking <see cref="IAIDecisionService.GetDecisionAsync"/> in the Decision action tests.</summary>
internal static class DecisionServiceSetup
{
    /// <summary>Answers every request with <paramref name="respond"/>.</summary>
    public static void Responds(this Mock<IAIDecisionService> service, Func<DecisionRequest, DecisionResponse> respond)
        => service
            .Setup(s => s.GetDecisionAsync(It.IsAny<Action<AIDecisionBuilder>>(), It.IsAny<DecisionRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Action<AIDecisionBuilder> _, DecisionRequest r, CancellationToken _) => respond(r));

    /// <summary>Answers every question with <paramref name="answer"/>.</summary>
    public static void Answers(this Mock<IAIDecisionService> service, Func<DecisionQuestion, DecisionAnswer> answer)
        => service.Responds(r => new DecisionResponse(r.Questions.Select(answer).ToList()));

    /// <summary>Throws <paramref name="exception"/> for every request.</summary>
    public static void Throws(this Mock<IAIDecisionService> service, Exception exception)
        => service
            .Setup(s => s.GetDecisionAsync(It.IsAny<Action<AIDecisionBuilder>>(), It.IsAny<DecisionRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(exception);

    /// <summary>Records each request and the builder callback it was sent with, then answers with <paramref name="respond"/>.</summary>
    public static void Records(
        this Mock<IAIDecisionService> service,
        List<(Action<AIDecisionBuilder> Configure, DecisionRequest Request)> sent,
        Func<DecisionRequest, DecisionResponse> respond)
        => service
            .Setup(s => s.GetDecisionAsync(It.IsAny<Action<AIDecisionBuilder>>(), It.IsAny<DecisionRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Action<AIDecisionBuilder> c, DecisionRequest r, CancellationToken _) =>
            {
                sent.Add((c, r));
                return respond(r);
            });

    /// <summary>The text of a candidate's or level's description.</summary>
    public static string TextOf(IEnumerable<AIContent> description)
        => string.Concat(description.OfType<TextContent>().Select(t => t.Text));

    public static void VerifyNeverCalled(this Mock<IAIDecisionService> service)
        => service.Verify(
            s => s.GetDecisionAsync(It.IsAny<Action<AIDecisionBuilder>>(), It.IsAny<DecisionRequest>(), It.IsAny<CancellationToken>()),
            Times.Never);

    public static DecisionAnswer Binary(string id, double trueProbability) => new BinaryDecisionAnswer(id, trueProbability);

    public static DecisionAnswer Choice(string id, string selected, double? confidence = null)
        => new ChoiceDecisionAnswer(id, selected, [new DecisionProbability(selected, 1.0)])
        {
            AdditionalProperties = confidence is null ? null : new AdditionalPropertiesDictionary { ["confidence"] = confidence.Value },
        };

    public static DecisionAnswer Score(string id, double score, double? confidence = null, IReadOnlyList<DecisionProbability>? probabilities = null)
        => new ScoreDecisionAnswer(id, score, probabilities ?? [])
        {
            AdditionalProperties = confidence is null ? null : new AdditionalPropertiesDictionary { ["confidence"] = confidence.Value },
        };
}
