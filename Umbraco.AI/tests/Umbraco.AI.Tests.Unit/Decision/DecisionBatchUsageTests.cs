#pragma warning disable UMBRACOAI_DECISION // Exercises the experimental decision capability surface
#pragma warning disable MEAI001 // M.E.AI's decision types are experimental

// DR-14 — Ask several questions in one call from C# (AC2): one model call, one usage record.

using System.Text.Json;
using Microsoft.Extensions.AI;
using Umbraco.AI.Core.Analytics.Usage;
using Umbraco.AI.Tests.Common.Fakes;

namespace Umbraco.AI.Tests.Unit.Decision;

public class DecisionBatchUsageTests
{
    #region Happy path

    public class GivenAThreeQuestionRequestThroughTheRealPipeline
    {
        [Fact]
        public async Task WritesExactlyOneUsageRecord()
        {
            var harness = await DecisionTrackingAndChecksHarness.CreateAsync(new FakeDecisionClient(_ => new DecisionResponse(
            [
                new BinaryDecisionAnswer("a", 0.9),
                new BinaryDecisionAnswer("b", 0.1),
                new BinaryDecisionAnswer("c", 0.5),
            ])));

            await harness.Client.GetDecisionAsync(new DecisionRequest(
            [
                new BinaryDecisionQuestion("a", "A?", "Yes", "No"),
                new BinaryDecisionQuestion("b", "B?", "Yes", "No"),
                new BinaryDecisionQuestion("c", "C?", "Yes", "No"),
            ])
            {
                State = JsonSerializer.SerializeToElement("text"),
            });

            harness.UsageRecordingServiceMock.Verify(
                x => x.QueueRecordUsageAsync(It.IsAny<AIUsageRecord>(), It.IsAny<CancellationToken>()),
                Times.Once);
        }
    }

    #endregion
}
