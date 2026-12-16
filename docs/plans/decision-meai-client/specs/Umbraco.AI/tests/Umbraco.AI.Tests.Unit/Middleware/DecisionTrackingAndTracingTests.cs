#pragma warning disable UMBRACOAI_DECISION // Exercises the experimental decision capability
#pragma warning disable MEAI001 // M.E.AI's decision types are experimental

// DEC-5 — Decision calls are tracked and traced (AC1-AC5).
//
// AC1-AC4 go through the real factory pipeline with a real AIOperationTracker
// (DecisionTrackingAndChecksHarness), with only the audit and usage sinks mocked; the audit prompt and
// response data are read back by serializing them to JSON, so the specs pin what lands in the audit
// entry rather than the anonymous types that build it. AC5 applies the real
// AIOpenTelemetryDecisionMiddleware and listens for its span, as AIOpenTelemetryDecisionBatchTests does.
//
// ASSUMPTIONS (T2-T4 builders confirm/adjust):
// - DecisionTrackingAndChecksHarness takes an IDecisionClient and exposes UsageRecordFactoryMock (the
//   Mock<IAIUsageRecordFactory> it already builds), so a spec can read the AIUsageRecordResult.
// - Audit prompt data keeps "Questions" (each with "Id"); response data keeps "Answers" keyed by
//   question id, each with "Kind" ("unanswered" for an UnansweredDecisionAnswer) and "Reason".
// - Prompt data gains "Contents": one entry per item with "MediaType", "Name" and "Size" (bytes).

using System.Diagnostics;
using System.Text.Json;
using Microsoft.Extensions.AI;
using Umbraco.AI.Core.Analytics.Usage;
using Umbraco.AI.Core.AuditLog;
using Umbraco.AI.Core.Decision;
using Umbraco.AI.Core.Telemetry;
using Umbraco.AI.Tests.Common.Fakes;
using Umbraco.AI.Tests.Unit.Decision;

namespace Umbraco.AI.Tests.Unit.Middleware;

public class DecisionTrackingAndTracingTests
{
    private const string DecisionSpanName = "gen_ai.decision";

    private sealed class Captured
    {
        public AIAuditPrompt? Prompt { get; set; }

        public AIAuditResponse? Response { get; set; }

        public AIUsageRecordResult? Usage { get; set; }

        public JsonElement PromptJson => JsonSerializer.SerializeToElement(Prompt!.Data);

        public JsonElement ResponseJson => JsonSerializer.SerializeToElement(Response!.Data);
    }

    private static DecisionRequest Request(IEnumerable<DecisionQuestion> questions, IList<AIContent>? contents = null) => new(questions.ToList())
    {
        State = JsonSerializer.SerializeToElement("Some text"),
        Contents = contents,
    };

    private static async Task<Captured> RunAsync(DecisionRequest request, DecisionResponse response)
    {
        var captured = new Captured();
        var harness = await DecisionTrackingAndChecksHarness.CreateAsync(new FakeDecisionClient(_ => response));

        harness.AuditLogServiceMock
            .Setup(x => x.QueueCompleteAuditLogAsync(
                It.IsAny<AIAuditLog>(), It.IsAny<AIAuditPrompt?>(), It.IsAny<AIAuditResponse?>(), It.IsAny<CancellationToken>()))
            .Callback<AIAuditLog, AIAuditPrompt?, AIAuditResponse?, CancellationToken>((_, p, r, _) =>
            {
                captured.Prompt = p;
                captured.Response = r;
            })
            .Returns(ValueTask.CompletedTask);
        harness.UsageRecordFactoryMock
            .Setup(x => x.Create(It.IsAny<AIUsageRecordContext>(), It.IsAny<AIUsageRecordResult>()))
            .Callback<AIUsageRecordContext, AIUsageRecordResult>((_, result) => captured.Usage = result)
            .Returns(() => new AIUsageRecord
            {
                Id = Guid.NewGuid(),
                Timestamp = DateTime.UtcNow,
                Capability = Umbraco.AI.Core.Models.AICapability.Decision,
                ProfileId = Guid.NewGuid(),
                ProfileAlias = "test-decision-profile",
                ProviderId = "fake-provider",
                ModelId = "fake-model-1",
                InputTokens = 0,
                OutputTokens = 0,
                TotalTokens = 0,
                DurationMs = 0,
                Status = AIUsageRecordStatus.Succeeded,
                CreatedAt = DateTime.UtcNow,
            });

        await harness.Client.GetDecisionAsync(request);
        return captured;
    }

    private static BinaryDecisionQuestion Spam() => new("spam", "Is this spam?", "Clearly spam", "Clearly genuine");

    private static ChoiceDecisionQuestion Topic() => new("topic", [new DecisionCandidate("news", "News"), new DecisionCandidate("blog", "Blog")], "Which topic?");

    #region Happy path

    // AC1
    public class GivenAResponseWith412InputAnd0OutputTokens
    {
        private readonly Captured _captured = RunAsync(
                Request([Spam()]),
                new DecisionResponse([new BinaryDecisionAnswer("spam", 0.9)])
                {
                    Usage = new UsageDetails { InputTokenCount = 412, OutputTokenCount = 0, TotalTokenCount = 412 },
                })
            .GetAwaiter().GetResult();

        [Fact(Skip = "Pending")]
        public void RecordsTheInputTokens() => _captured.Usage!.Usage!.InputTokenCount.ShouldBe(412);

        [Fact(Skip = "Pending")]
        public void RecordsTheOutputTokens() => _captured.Usage!.Usage!.OutputTokenCount.ShouldBe(0);
    }

    // AC2
    public class GivenABinaryAndAChoiceQuestion
    {
        private readonly Captured _captured = RunAsync(
                Request([Spam(), Topic()]),
                new DecisionResponse(
                [
                    new BinaryDecisionAnswer("spam", 0.9),
                    new ChoiceDecisionAnswer("topic", "news", [new DecisionProbability("news", 0.7), new DecisionProbability("blog", 0.3)]),
                ]))
            .GetAwaiter().GetResult();

        [Fact(Skip = "Pending")]
        public void ListsBothQuestionsById()
            => _captured.PromptJson.GetProperty("Questions").EnumerateArray()
                .Select(q => q.GetProperty("Id").GetString()).ShouldBe(["spam", "topic"]);

        [Fact(Skip = "Pending")]
        public void ListsBothAnswersByQuestionId()
            => _captured.ResponseJson.GetProperty("Answers").EnumerateObject()
                .Select(a => a.Name).ShouldBe(["spam", "topic"]);
    }

    // AC3
    public class GivenAnUnansweredAnswerWithReasonRefusal
    {
        private readonly Captured _captured = RunAsync(
                Request([Spam()]),
                new DecisionResponse([new UnansweredDecisionAnswer("spam", DecisionKind.Binary) { Reason = DecisionUnansweredReason.Refusal }]))
            .GetAwaiter().GetResult();

        private JsonElement Answer => _captured.ResponseJson.GetProperty("Answers").GetProperty("spam");

        [Fact(Skip = "Pending")]
        public void RecordsTheQuestionAsUnanswered() => Answer.GetProperty("Kind").GetString().ShouldBe("unanswered");

        [Fact(Skip = "Pending")]
        public void RecordsTheReasonRefusal() => Answer.GetProperty("Reason").GetString().ShouldBe("refusal");
    }

    // AC4
    public class GivenA52KbPngNamedHeroPng
    {
        private static readonly byte[] ImageBytes = Enumerable.Range(0, 52 * 1024).Select(i => (byte)(i % 251)).ToArray();

        private readonly Captured _captured = RunAsync(
                Request([Spam()], [new DataContent(ImageBytes, "image/png") { Name = "hero.png" }]),
                new DecisionResponse([new BinaryDecisionAnswer("spam", 0.1)]))
            .GetAwaiter().GetResult();

        private JsonElement Item => _captured.PromptJson.GetProperty("Contents").EnumerateArray().Single();

        [Fact(Skip = "Pending")]
        public void ListsTheMediaType() => Item.GetProperty("MediaType").GetString().ShouldBe("image/png");

        [Fact(Skip = "Pending")]
        public void ListsTheName() => Item.GetProperty("Name").GetString().ShouldBe("hero.png");

        [Fact(Skip = "Pending")]
        public void ListsTheSize() => Item.GetProperty("Size").GetInt64().ShouldBe(52 * 1024);

        [Fact(Skip = "Pending")]
        public void HoldsNoneOfTheImageData()
            => _captured.PromptJson.GetRawText().ShouldNotContain(Convert.ToBase64String(ImageBytes[..48]));
    }

    // AC5
    public class GivenARequestWithTwoImages
    {
        private readonly Activity? _activity;

        public GivenARequestWithTwoImages()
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

            var client = new AIOpenTelemetryDecisionMiddleware().Apply(
                new FakeDecisionClient(_ => new DecisionResponse([new BinaryDecisionAnswer("spam", 0.4)])));
            var images = new List<AIContent>
            {
                new DataContent(new byte[] { 1, 2, 3 }, "image/png") { Name = "one.png" },
                new DataContent(new byte[] { 4, 5, 6 }, "image/png") { Name = "two.png" },
            };
            client.GetDecisionAsync(Request([Spam()], images)).GetAwaiter().GetResult();

            _activity = captured;
        }

        [Fact(Skip = "Pending")]
        public void TagsTheContentCount() => _activity!.GetTagItem("gen_ai.decision.content_count").ShouldBe(2);
    }

    #endregion
}
