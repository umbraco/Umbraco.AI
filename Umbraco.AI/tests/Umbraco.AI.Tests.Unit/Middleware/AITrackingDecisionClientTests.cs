#pragma warning disable UMBRACOAI_DECISION // Exercises the experimental decision capability
#pragma warning disable MEAI001 // M.E.AI's decision types are experimental

using System.Text.Json;

using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using Umbraco.AI.Core;
using Umbraco.AI.Core.Analytics;
using Umbraco.AI.Core.Analytics.Usage;
using Umbraco.AI.Core.AuditLog;
using Umbraco.AI.Core.Decision;
using Umbraco.AI.Core.Models;
using Umbraco.AI.Core.Observability;
using Umbraco.AI.Core.RuntimeContext;
using Umbraco.AI.Tests.Common.Fakes;
using Umbraco.AI.Tests.Unit.Observability;

namespace Umbraco.AI.Tests.Unit.Middleware;

/// <summary>
/// DC-3 (AC2). One representative happy-path case, mirroring
/// <c>AITrackingSpeechToTextClientTests</c> — the same shared <see cref="AIOperationTracker"/>
/// backs every capability's tracking client, so this proves Decision plugs into it the same way
/// rather than re-testing every failure/cancellation branch <c>AITrackingSpeechToTextClientTests</c>
/// already covers for the tracker itself.
/// </summary>
public class AITrackingDecisionClientTests
{
    private readonly Mock<IAIRuntimeContextAccessor> _contextAccessorMock;
    private readonly Mock<IAIAuditLogService> _auditLogServiceMock;
    private readonly Mock<IAIAuditLogFactory> _auditLogFactoryMock;
    private readonly Mock<IAIUsageRecordingService> _usageRecordingServiceMock;
    private readonly Mock<IAIUsageRecordFactory> _usageRecordFactoryMock;
    private readonly Mock<IOptionsMonitor<AIAuditLogOptions>> _auditLogOptionsMock;
    private readonly Mock<IOptionsMonitor<AIAnalyticsOptions>> _analyticsOptionsMock;
    private readonly AIAuditLog _auditLog;

    public AITrackingDecisionClientTests()
    {
        _contextAccessorMock = new Mock<IAIRuntimeContextAccessor>();
        _auditLogServiceMock = new Mock<IAIAuditLogService>();
        _auditLogFactoryMock = new Mock<IAIAuditLogFactory>();
        _usageRecordingServiceMock = new Mock<IAIUsageRecordingService>();
        _usageRecordFactoryMock = new Mock<IAIUsageRecordFactory>();

        _auditLogOptionsMock = new Mock<IOptionsMonitor<AIAuditLogOptions>>();
        _auditLogOptionsMock.Setup(x => x.CurrentValue).Returns(new AIAuditLogOptions { Enabled = true });

        _analyticsOptionsMock = new Mock<IOptionsMonitor<AIAnalyticsOptions>>();
        _analyticsOptionsMock.Setup(x => x.CurrentValue).Returns(new AIAnalyticsOptions { Enabled = true });

        var runtimeContext = new AIRuntimeContext([]);
        runtimeContext.SetValue(Constants.ContextKeys.ProfileId, Guid.NewGuid());
        runtimeContext.SetValue(Constants.ContextKeys.ProfileAlias, "test-decision-profile");
        runtimeContext.SetValue(Constants.ContextKeys.ProviderId, "fake-decision-provider");
        runtimeContext.SetValue(Constants.ContextKeys.ModelId, "test-model-1");
        _contextAccessorMock.Setup(x => x.Context).Returns(runtimeContext);

        _auditLog = new AIAuditLog { Id = Guid.NewGuid() };
        _auditLogFactoryMock
            .Setup(x => x.Create(It.IsAny<AIAuditContext>(), It.IsAny<IReadOnlyDictionary<string, string>?>(), It.IsAny<Guid?>()))
            .Returns(_auditLog);
        _auditLogServiceMock
            .Setup(x => x.QueueStartAuditLogAsync(It.IsAny<AIAuditLog>(), It.IsAny<CancellationToken>()))
            .Returns(ValueTask.CompletedTask);
        _auditLogServiceMock
            .Setup(x => x.QueueCompleteAuditLogAsync(It.IsAny<AIAuditLog>(), It.IsAny<AIAuditPrompt?>(), It.IsAny<AIAuditResponse?>(), It.IsAny<CancellationToken>()))
            .Returns(ValueTask.CompletedTask);
    }

    private static DecisionRequest OneQuestion(DecisionQuestion question) => new([question])
    {
        State = JsonSerializer.SerializeToElement("text"),
    };

    private static BinaryDecisionQuestion SpamQuestion() => new("q", "is this spam?", "Spam", "Not spam");

    private static ChoiceDecisionQuestion PickQuestion()
        => new("q", [new DecisionCandidate("a", "A"), new DecisionCandidate("b", "B")], "Pick");

    private static ScoreDecisionQuestion RateQuestion()
        => new("q", [new DecisionScoreLevel("l0", "Level 0"), new DecisionScoreLevel("l1", "Level 1")], "Rate");

    private static FakeDecisionClient Answering(params DecisionAnswer[] answers) => new(_ => new DecisionResponse(answers.ToList()));

    private static FakeDecisionClient AnsweringSpam() => Answering(new BinaryDecisionAnswer("q", 0.9));

    private static DecisionAnswer ChoiceAnswer() => new ChoiceDecisionAnswer("q", "a", [new DecisionProbability("a", 1), new DecisionProbability("b", 0)]);

    private static DecisionAnswer ScoreAnswer() => new ScoreDecisionAnswer("q", 1, [new DecisionProbability("l0", 0.2), new DecisionProbability("l1", 0.8)]);

    private async Task<CapturedAudit> TrackAsync(FakeDecisionClient fakeClient, DecisionRequest request)
    {
        var captured = CaptureCompletedAudit();
        var client = new AITrackingDecisionClient(fakeClient, CreateTracker());

        await client.GetDecisionAsync(request);

        return captured;
    }

    private static object? FirstQuestion(CapturedAudit captured)
        => ((JsonElement)GetProperty(captured.Prompt?.Data, "Questions")!).EnumerateArray().Single();

    private static object? AnswerFor(CapturedAudit captured, string questionId)
        => ((JsonElement)GetProperty(captured.Response?.Data, "Answers")!).GetProperty(questionId);

    [Fact]
    public async Task GetDecisionAsync_OnSuccess_QueuesCompleteAudit()
    {
        var client = new AITrackingDecisionClient(AnsweringSpam(), CreateTracker());

        await client.GetDecisionAsync(OneQuestion(SpamQuestion()));

        _auditLogServiceMock.Verify(x => x.QueueCompleteAuditLogAsync(
            _auditLog,
            It.IsAny<AIAuditPrompt?>(),
            It.IsAny<AIAuditResponse?>(),
            CancellationToken.None), Times.Once);
    }

    [Fact]
    public async Task GetDecisionAsync_OnSuccess_RecordsTheResponseUsageInAuditData()
    {
        var usage = new UsageDetails { InputTokenCount = 10, OutputTokenCount = 5, TotalTokenCount = 15 };
        var fakeClient = new FakeDecisionClient(_ => new DecisionResponse([new BinaryDecisionAnswer("q", 0.9)]) { Usage = usage });

        var captured = await TrackAsync(fakeClient, OneQuestion(SpamQuestion()));

        captured.Response!.Usage.ShouldBe(usage);
    }

    // Snapshot content: the audit entry must carry the request's own state, every question's id, and
    // each answer keyed by the question id it answers.

    [Fact]
    public async Task GetDecisionAsync_RecordsTheRequestStateInPromptData()
    {
        var captured = await TrackAsync(AnsweringSpam(), OneQuestion(SpamQuestion()));

        GetProperty(captured.Prompt?.Data, "State").ShouldBe("text");
    }

    [Fact]
    public async Task GetDecisionAsync_RecordsTheQuestionIdInPromptData()
    {
        var captured = await TrackAsync(AnsweringSpam(), OneQuestion(SpamQuestion()));

        GetProperty(FirstQuestion(captured), "Id").ShouldBe("q");
    }

    [Fact]
    public async Task GetDecisionAsync_RecordsTheQuestionInstructionsAsTextInPromptData()
    {
        var captured = await TrackAsync(AnsweringSpam(), OneQuestion(SpamQuestion()));

        GetProperty(FirstQuestion(captured), "Instructions").ShouldBe("is this spam?");
    }

    [Fact]
    public async Task GetDecisionAsync_WithATwoQuestionRequest_RecordsEveryQuestionInPromptData()
    {
        var captured = await TrackAsync(
            Answering(new BinaryDecisionAnswer("a", 0.9), new BinaryDecisionAnswer("b", 0.1)),
            new DecisionRequest(
            [
                new BinaryDecisionQuestion("a", "One?", "Yes", "No"),
                new BinaryDecisionQuestion("b", "Two?", "Yes", "No"),
            ])
            {
                State = JsonSerializer.SerializeToElement("text"),
            });

        ((JsonElement)GetProperty(captured.Prompt?.Data, "Questions")!).GetArrayLength().ShouldBe(2);
    }

    [Fact]
    public async Task GetDecisionAsync_RecordsTheAnswerUnderItsQuestionIdInAuditData()
    {
        var captured = await TrackAsync(AnsweringSpam(), OneQuestion(SpamQuestion()));

        GetProperty(AnswerFor(captured, "q"), "TrueProbability").ShouldBe(0.9);
    }

    // BuildPromptData/BuildResponseData have one switch arm per question/answer kind. These pin each
    // arm through the real GetDecisionAsync -> audit pipeline, since both methods are private.

    [Fact]
    public async Task GetDecisionAsync_WithAChoiceQuestion_RecordsChoiceKindInPromptData()
    {
        var captured = await TrackAsync(Answering(ChoiceAnswer()), OneQuestion(PickQuestion()));

        GetProperty(FirstQuestion(captured), "Kind").ShouldBe("choice");
    }

    [Fact]
    public async Task GetDecisionAsync_WithAChoiceQuestion_RecordsChoiceKindInAuditData()
    {
        var captured = await TrackAsync(Answering(ChoiceAnswer()), OneQuestion(PickQuestion()));

        GetProperty(AnswerFor(captured, "q"), "Kind").ShouldBe("choice");
    }

    [Fact]
    public async Task GetDecisionAsync_WithAScoreQuestion_RecordsScoreKindInPromptData()
    {
        var captured = await TrackAsync(Answering(ScoreAnswer()), OneQuestion(RateQuestion()));

        GetProperty(FirstQuestion(captured), "Kind").ShouldBe("score");
    }

    [Fact]
    public async Task GetDecisionAsync_WithAScoreQuestion_RecordsScoreKindInAuditData()
    {
        var captured = await TrackAsync(Answering(ScoreAnswer()), OneQuestion(RateQuestion()));

        GetProperty(AnswerFor(captured, "q"), "Kind").ShouldBe("score");
    }

    [Fact]
    public async Task GetDecisionAsync_WithAChoiceAnswerCarryingConfidence_RecordsItInAuditData()
    {
        var answer = ChoiceAnswer();
        answer.AdditionalProperties = new AdditionalPropertiesDictionary { [AIDecisionAnswerProperties.Confidence] = 0.8 };

        var captured = await TrackAsync(Answering(answer), OneQuestion(PickQuestion()));

        GetProperty(AnswerFor(captured, "q"), "Confidence").ShouldBe(0.8);
    }

    // DEC-5 AC3: an unanswered answer is audited as unanswered, with its reason.

    [Fact]
    public async Task GetDecisionAsync_WithAnUnansweredAnswer_RecordsItAsUnansweredInAuditData()
    {
        var unanswered = new UnansweredDecisionAnswer("q", DecisionKind.Binary) { Reason = DecisionUnansweredReason.Refusal };

        var captured = await TrackAsync(Answering(unanswered), OneQuestion(SpamQuestion()));

        GetProperty(AnswerFor(captured, "q"), "Unanswered").ShouldBe(true);
    }

    [Fact]
    public async Task GetDecisionAsync_WithAnUnansweredAnswer_RecordsItsReasonInAuditData()
    {
        var unanswered = new UnansweredDecisionAnswer("q", DecisionKind.Binary) { Reason = DecisionUnansweredReason.Refusal };

        var captured = await TrackAsync(Answering(unanswered), OneQuestion(SpamQuestion()));

        GetProperty(AnswerFor(captured, "q"), "Reason").ShouldBe("refusal");
    }

    [Fact]
    public async Task GetDecisionAsync_WithAnUnansweredAnswerAndNoReason_RecordsANullReasonNotAnEmptyString()
    {
        var unanswered = new UnansweredDecisionAnswer("q", DecisionKind.Binary);

        var captured = await TrackAsync(Answering(unanswered), OneQuestion(SpamQuestion()));

        captured.Response!.Data.ShouldBeOfType<string>().ShouldContain("\"reason\":null");
    }

    [Fact]
    public async Task GetDecisionAsync_WithANonFileContent_RecordsItsClrTypeInTypeNotName()
    {
        var request = new DecisionRequest([SpamQuestion()])
        {
            State = JsonSerializer.SerializeToElement("text"),
            Contents = [new TextContent("hello")],
        };

        var captured = await TrackAsync(AnsweringSpam(), request);

        GetProperty(FirstContent(captured), "Type").ShouldBe("TextContent");
        GetProperty(FirstContent(captured), "Name").ShouldBeNull();
    }

    // DEC-5 AC1: usage of 412 input and 0 output tokens is recorded as is.

    [Fact]
    public async Task GetDecisionAsync_RecordsTheInputTokensOfTheResponseUsage()
    {
        var usage = new UsageDetails { InputTokenCount = 412, OutputTokenCount = 0 };
        var fakeClient = new FakeDecisionClient(_ => new DecisionResponse([new BinaryDecisionAnswer("q", 0.9)]) { Usage = usage });

        var captured = await TrackAsync(fakeClient, OneQuestion(SpamQuestion()));

        captured.Response!.Usage!.InputTokenCount.ShouldBe(412);
    }

    [Fact]
    public async Task GetDecisionAsync_RecordsZeroOutputTokensOfTheResponseUsage()
    {
        var usage = new UsageDetails { InputTokenCount = 412, OutputTokenCount = 0 };
        var fakeClient = new FakeDecisionClient(_ => new DecisionResponse([new BinaryDecisionAnswer("q", 0.9)]) { Usage = usage });

        var captured = await TrackAsync(fakeClient, OneQuestion(SpamQuestion()));

        captured.Response!.Usage!.OutputTokenCount.ShouldBe(0);
    }

    // DEC-5 AC4: images are summarized (media type, name, size), never stored.

    private static DecisionRequest WithHeroImage() => new([SpamQuestion()])
    {
        State = JsonSerializer.SerializeToElement("text"),
        Contents = [new DataContent(new byte[52 * 1024], "image/png") { Name = "hero.png" }],
    };

    private static object? FirstContent(CapturedAudit captured)
        => ((JsonElement)GetProperty(captured.Prompt?.Data, "Contents")!).EnumerateArray().Single();

    [Fact]
    public async Task GetDecisionAsync_WithAnImage_RecordsItsMediaTypeInPromptData()
    {
        var captured = await TrackAsync(AnsweringSpam(), WithHeroImage());

        GetProperty(FirstContent(captured), "MediaType").ShouldBe("image/png");
    }

    [Fact]
    public async Task GetDecisionAsync_WithAnImage_RecordsItsNameInPromptData()
    {
        var captured = await TrackAsync(AnsweringSpam(), WithHeroImage());

        GetProperty(FirstContent(captured), "Name").ShouldBe("hero.png");
    }

    [Fact]
    public async Task GetDecisionAsync_WithAnImage_RecordsItsSizeInBytesInPromptData()
    {
        var captured = await TrackAsync(AnsweringSpam(), WithHeroImage());

        GetProperty(FirstContent(captured), "Size").ShouldBe(52 * 1024);
    }

    [Fact]
    public async Task GetDecisionAsync_WithAnImage_HoldsNoImageDataInPromptData()
    {
        var captured = await TrackAsync(AnsweringSpam(), WithHeroImage());

        ((string)captured.Prompt!.Data!).ShouldNotContain("data:image");
    }

    [Fact]
    public async Task GetDecisionAsync_WithAnImage_PromptDataStaysSmall()
    {
        var captured = await TrackAsync(AnsweringSpam(), WithHeroImage());

        // 52 KB of zeros would be ~70 KB as base64; a summary is a few hundred bytes.
        ((string)captured.Prompt!.Data!).Length.ShouldBeLessThan(2000);
    }

    private static DecisionRequest WithUri(UriContent content) => new([SpamQuestion()])
    {
        State = JsonSerializer.SerializeToElement("text"),
        Contents = [content],
    };

    [Fact]
    public async Task GetDecisionAsync_WithAnHttpsUri_RecordsItsFileNameInPromptData()
    {
        var captured = await TrackAsync(AnsweringSpam(), WithUri(new UriContent(new Uri("https://cdn.example.com/media/hero.png"), "image/png")));

        GetProperty(FirstContent(captured), "Name").ShouldBe("hero.png");
    }

    [Fact]
    public async Task GetDecisionAsync_WithASasStyleUri_HoldsNoQueryTokenInPromptData()
    {
        var captured = await TrackAsync(AnsweringSpam(), WithUri(new UriContent(new Uri("https://cdn.example.com/hero.png?sig=SECRET-TOKEN"), "image/png")));

        ((string)captured.Prompt!.Data!).ShouldNotContain("SECRET-TOKEN");
    }

    [Fact]
    public async Task GetDecisionAsync_WithADataUri_HoldsNoPayloadInPromptData()
    {
        var captured = await TrackAsync(AnsweringSpam(), WithUri(new UriContent(new Uri("data:image/png;base64,SECRETPAYLOAD"), "image/png")));

        ((string)captured.Prompt!.Data!).ShouldNotContain("SECRETPAYLOAD");
    }

    [Fact]
    public async Task GetDecisionAsync_WithARelativeUri_DoesNotThrow()
    {
        await Should.NotThrowAsync(() => TrackAsync(AnsweringSpam(), WithUri(new UriContent(new Uri("media/hero.png", UriKind.Relative), "image/png"))));
    }

    // The audit pipeline ToString()s unknown objects, so the snapshots must be readable JSON text.

    [Fact]
    public async Task GetDecisionAsync_HandsThePromptToTheAuditAsJsonText()
    {
        var captured = await TrackAsync(AnsweringSpam(), WithHeroImage());

        var json = captured.Prompt!.Data.ShouldBeOfType<string>();

        json.ShouldSatisfyAllConditions(
            () => json.ShouldContain("\"id\":\"q\""),
            () => json.ShouldContain("\"mediaType\":\"image/png\""),
            () => json.ShouldContain("\"name\":\"hero.png\""));
    }

    [Fact]
    public async Task GetDecisionAsync_HandsTheAnswersToTheAuditAsJsonText()
    {
        var unanswered = new UnansweredDecisionAnswer("q", DecisionKind.Binary) { Reason = DecisionUnansweredReason.Refusal };

        var captured = await TrackAsync(Answering(unanswered), OneQuestion(SpamQuestion()));

        var json = captured.Response!.Data.ShouldBeOfType<string>();

        json.ShouldSatisfyAllConditions(
            () => json.ShouldContain("\"q\":{"),
            () => json.ShouldContain("\"unanswered\":true"),
            () => json.ShouldContain("\"reason\":\"refusal\""));
    }

    [Fact]
    public async Task GetDecisionAsync_WhenTheInnerClientThrows_StillHasTheJsonPromptSnapshot()
    {
        var captured = CaptureFailedAudit();
        var client = new AITrackingDecisionClient(new FakeDecisionClient(_ => throw new InvalidOperationException("boom")), CreateTracker());

        await Should.ThrowAsync<InvalidOperationException>(() => client.GetDecisionAsync(OneQuestion(SpamQuestion())));

        captured.Prompt!.Data.ShouldBeOfType<string>().ShouldContain("\"id\":\"q\"");
    }

    private CapturedAudit CaptureFailedAudit()
    {
        var captured = new CapturedAudit();

        _auditLogServiceMock
            .Setup(x => x.QueueRecordAuditLogFailureAsync(
                It.IsAny<AIAuditLog>(), It.IsAny<AIAuditPrompt?>(), It.IsAny<Exception>(), It.IsAny<CancellationToken>()))
            .Callback<AIAuditLog, AIAuditPrompt?, Exception, CancellationToken>((_, p, _, _) => captured.Prompt = p)
            .Returns(ValueTask.CompletedTask);

        return captured;
    }

    private AIOperationTracker CreateTracker() => new(
        _contextAccessorMock.Object,
        TestOperationRecorders.Default(_auditLogServiceMock.Object, _auditLogFactoryMock.Object, _auditLogOptionsMock.Object, _usageRecordingServiceMock.Object, _usageRecordFactoryMock.Object, _analyticsOptionsMock.Object),
        NullLogger<AIOperationTracker>.Instance);

    /// <summary>
    /// Wires <see cref="IAIAuditLogService.QueueCompleteAuditLogAsync"/> to record the prompt/response
    /// passed to it, so a test can inspect what <c>AITrackingDecisionClient</c> built for them after
    /// awaiting <c>GetResponseAsync</c>.
    /// </summary>
    private CapturedAudit CaptureCompletedAudit()
    {
        var captured = new CapturedAudit();

        _auditLogServiceMock
            .Setup(x => x.QueueCompleteAuditLogAsync(
                It.IsAny<AIAuditLog>(), It.IsAny<AIAuditPrompt?>(), It.IsAny<AIAuditResponse?>(), It.IsAny<CancellationToken>()))
            .Callback<AIAuditLog, AIAuditPrompt?, AIAuditResponse?, CancellationToken>((_, p, r, _) =>
            {
                captured.Prompt = p;
                captured.Response = r;
            })
            .Returns(ValueTask.CompletedTask);

        return captured;
    }

    /// <summary>Reads a property off the JSON <c>BuildPromptData</c>/<c>BuildResponseData</c> snapshot.</summary>
    private static object? GetProperty(object? data, string propertyName)
    {
        // The audit data is a JSON string (the audit pipeline would otherwise ToString() it); camelCase names.
        var element = data is JsonElement e ? e : JsonDocument.Parse((string)data!).RootElement;
        var name = char.ToLowerInvariant(propertyName[0]) + propertyName[1..];
        if (!element.TryGetProperty(name, out var value))
        {
            return null;
        }

        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString(),
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.Number => value.TryGetInt32(out var i) ? i : value.GetDouble(),
            JsonValueKind.Null => null,
            _ => value.Clone(),
        };
    }

    private sealed class CapturedAudit
    {
        public AIAuditPrompt? Prompt { get; set; }

        public AIAuditResponse? Response { get; set; }
    }
}
