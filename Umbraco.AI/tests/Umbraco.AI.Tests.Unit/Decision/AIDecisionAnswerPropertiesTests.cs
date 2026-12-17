#pragma warning disable UMBRACOAI_DECISION // Exercises the experimental decision capability surface
#pragma warning disable MEAI001 // M.E.AI's decision types are experimental

using System.Text.Json;
using Microsoft.Extensions.AI;
using Umbraco.AI.Core.Decision;

namespace Umbraco.AI.Tests.Unit.Decision;

public class AIDecisionAnswerPropertiesTests
{
    private static double? Read(object? stored)
    {
        var answer = new BinaryDecisionAnswer("q", 0.5)
        {
            AdditionalProperties = new AdditionalPropertiesDictionary { [AIDecisionAnswerProperties.Confidence] = stored },
        };

        return AIDecisionAnswerProperties.ReadConfidence(answer);
    }

    [Fact]
    public void ReadsADouble() => Read(0.25d).ShouldBe(0.25);

    [Fact]
    public void ReadsAFloat() => Read(0.5f).ShouldBe(0.5);

    [Fact]
    public void ReadsADecimal() => Read(0.75m).ShouldBe(0.75);

    [Fact]
    public void ReadsAnInt() => Read(1).ShouldBe(1.0);

    [Fact]
    public void ReadsALong() => Read(0L).ShouldBe(0.0);

    [Fact]
    public void ReadsAJsonNumber() => Read(JsonDocument.Parse("0.9").RootElement).ShouldBe(0.9);

    [Fact]
    public void ReadsNullFromAString() => Read("high").ShouldBeNull();

    [Fact]
    public void ReadsNullWhenAbsent() => AIDecisionAnswerProperties.ReadConfidence(new BinaryDecisionAnswer("q", 0.5)).ShouldBeNull();
}
