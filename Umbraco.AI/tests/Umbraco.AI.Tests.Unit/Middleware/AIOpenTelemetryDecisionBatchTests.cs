#pragma warning disable UMBRACOAI_DECISION // Exercises the experimental decision capability
#pragma warning disable MEAI001 // M.E.AI's decision types are experimental

// DR-14 — Ask several questions in one call from C# (AC4): batch telemetry tags.
//
// Replaces the per-kind "gen_ai.request.kind" tests in AIOpenTelemetryDecisionMiddlewareTests.

using System.Diagnostics;
using System.Text.Json;
using Microsoft.Extensions.AI;
using Umbraco.AI.Core.Decision;
using Umbraco.AI.Core.Telemetry;
using Umbraco.AI.Tests.Common.Fakes;

namespace Umbraco.AI.Tests.Unit.Middleware;

public class AIOpenTelemetryDecisionBatchTests
{
    /// <summary>Filter the process-wide listener to this middleware's span (see otel-test-shared-activity-source).</summary>
    private const string DecisionSpanName = "gen_ai.decision";

    private static BinaryDecisionQuestion Binary(string id) => new(id, $"Question {id}?", "Yes", "No");

    private static ScoreDecisionQuestion Quality()
        => new("quality", [new DecisionScoreLevel("poor", "Poor"), new DecisionScoreLevel("good", "Good")], "How good?");

    private static DecisionRequest BinaryAndScore() => new([Binary("spam"), Quality()])
    {
        State = JsonSerializer.SerializeToElement("text"),
    };

    private static ScoreDecisionAnswer QualityAnswer()
        => new("quality", 1, [new DecisionProbability("poor", 0.0), new DecisionProbability("good", 1.0)]);

    private static FakeDecisionClient AnsweringBoth() => new(_ => new DecisionResponse(
        [new BinaryDecisionAnswer("spam", 0.9), QualityAnswer()]));

    private static async Task<Activity?> CaptureActivityAsync(FakeDecisionClient innerClient, DecisionRequest request)
    {
        Activity? captured = null;
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == AITelemetry.SourceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = activity =>
            {
                if (activity.OperationName == DecisionSpanName)
                {
                    captured = activity;
                }
            },
        };
        ActivitySource.AddActivityListener(listener);

        var client = new AIOpenTelemetryDecisionMiddleware().Apply(innerClient);
        await client.GetDecisionAsync(request);

        return captured;
    }

    #region Happy path

    public class GivenABinaryAndAScoreQuestion
    {
        private readonly Activity? _activity = CaptureActivityAsync(AnsweringBoth(), BinaryAndScore()).GetAwaiter().GetResult();

        [Fact]
        public void TagsTheQuestionCount() => _activity!.GetTagItem("gen_ai.decision.question_count").ShouldBe(2);

        [Fact]
        public void TagsTheDistinctKinds() => _activity!.GetTagItem("gen_ai.request.kind").ShouldBe("binary,score");

        [Fact]
        public void NoLongerTagsAResponseConfidence() => _activity!.GetTagItem("gen_ai.response.confidence").ShouldBeNull();
    }

    public class GivenTwoBinaryQuestionsAndAScoreQuestion
    {
        private static DecisionRequest Request() => new([Binary("spam"), Binary("urgent"), Quality()])
        {
            State = JsonSerializer.SerializeToElement("text"),
        };

        private static FakeDecisionClient AnsweringAll() => new(_ => new DecisionResponse(
            [new BinaryDecisionAnswer("spam", 0.9), new BinaryDecisionAnswer("urgent", 0.1), QualityAnswer()]));

        private readonly Activity? _activity = CaptureActivityAsync(AnsweringAll(), Request()).GetAwaiter().GetResult();

        [Fact]
        public void TagsTheRepeatedKindOnlyOnce() => _activity!.GetTagItem("gen_ai.request.kind").ShouldBe("binary,score");
    }

    #endregion
}
