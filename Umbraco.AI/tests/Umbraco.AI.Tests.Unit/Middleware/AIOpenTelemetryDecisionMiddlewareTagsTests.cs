#pragma warning disable UMBRACOAI_DECISION // Exercises the experimental decision capability
#pragma warning disable MEAI001 // M.E.AI's decision types are experimental

using System.Diagnostics;
using System.Text.Json;
using Microsoft.Extensions.AI;
using Umbraco.AI.Core.Decision;
using Umbraco.AI.Core.Telemetry;
using Umbraco.AI.Tests.Common.Fakes;

namespace Umbraco.AI.Tests.Unit.Middleware;

/// <summary>
/// #562: a decision call's gen_ai span carries the tracked call's tags, like Chat's does.
/// </summary>
public class AIOpenTelemetryDecisionMiddlewareTagsTests
{
    /// <summary>Filter the process-wide listener to this middleware's span (see otel-test-shared-activity-source).</summary>
    private const string DecisionSpanName = "gen_ai.decision";

    [Fact]
    public async Task GetDecisionAsync_TagsTheGenAiSpan()
    {
        // Arrange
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

        var client = new AIOpenTelemetryDecisionMiddleware().Apply(new FakeDecisionClient());
        var tags = new Dictionary<string, string> { [AITelemetry.Tags.ProfileAlias] = "decision-profile" };

        // Act
        using (AITraceTags.Enter(tags))
        {
            await client.GetDecisionAsync(new DecisionRequest([new BinaryDecisionQuestion("spam", "Is this spam?", "Spam", "Not spam")])
            {
                State = JsonSerializer.SerializeToElement("text"),
            });
        }

        // Assert
        captured.ShouldNotBeNull();
        captured.Source.Name.ShouldBe(AITelemetry.SourceName);
        captured.GetTagItem(AITelemetry.Tags.ProfileAlias).ShouldBe("decision-profile");
    }

    [Fact]
    public async Task GetDecisionAsync_NestedCallWithNoTags_DoesNotShowItsParentsTags()
    {
        // Arrange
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

        var client = new AIOpenTelemetryDecisionMiddleware().Apply(new FakeDecisionClient());

        // Act
        using (AITraceTags.Enter(new Dictionary<string, string> { [AITelemetry.Tags.ProfileAlias] = "parent" }))
        using (AITraceTags.Enter(new Dictionary<string, string>()))
        {
            await client.GetDecisionAsync(new DecisionRequest([new BinaryDecisionQuestion("spam", "Is this spam?", "Spam", "Not spam")])
            {
                State = JsonSerializer.SerializeToElement("text"),
            });
        }

        // Assert
        captured.ShouldNotBeNull();
        captured.GetTagItem(AITelemetry.Tags.ProfileAlias).ShouldBeNull();
    }

    // DEC-5 AC5
    [Fact]
    public async Task GetDecisionAsync_WithTwoImages_TagsTheContentCount()
    {
        // Arrange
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

        var client = new AIOpenTelemetryDecisionMiddleware().Apply(new FakeDecisionClient());

        // Act
        await client.GetDecisionAsync(new DecisionRequest([new BinaryDecisionQuestion("spam", "Is this on brand?", "Yes", "No")])
        {
            State = JsonSerializer.SerializeToElement("text"),
            Contents =
            [
                new DataContent(new byte[] { 1 }, "image/png"),
                new DataContent(new byte[] { 2 }, "image/png"),
            ],
        });

        // Assert
        captured.ShouldNotBeNull();
        captured.GetTagItem("gen_ai.decision.content_count").ShouldBe(2);
    }
}
