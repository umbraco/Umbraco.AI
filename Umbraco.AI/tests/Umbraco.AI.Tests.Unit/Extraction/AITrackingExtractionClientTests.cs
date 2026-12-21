#pragma warning disable UMBRACOAI_EXTRACTION // Exercises the experimental extraction capability

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using Umbraco.AI.Core;
using Umbraco.AI.Core.Analytics;
using Umbraco.AI.Core.Analytics.Usage;
using Umbraco.AI.Core.AuditLog;
using Umbraco.AI.Core.Extraction;
using Umbraco.AI.Core.Observability;
using Umbraco.AI.Core.RuntimeContext;
using Umbraco.AI.Tests.Common.Fakes;
using Umbraco.AI.Tests.Unit.Observability;

namespace Umbraco.AI.Tests.Unit.Extraction;

/// <summary>
/// The audit pipeline ToString()s anything it doesn't know how to format, so the extraction prompt and
/// response snapshots must reach it as readable JSON text, not as objects whose nested lists and
/// dictionaries print as .NET type names. Field ids are kept as given (not camelCased), so one is PascalCase.
/// </summary>
public class AITrackingExtractionClientTests
{
    private readonly Mock<IAIAuditLogService> _auditLogServiceMock = new();
    private readonly Mock<IAIAuditLogFactory> _auditLogFactoryMock = new();
    private readonly Mock<IAIRuntimeContextAccessor> _contextAccessorMock = new();
    private readonly Mock<IOptionsMonitor<AIAuditLogOptions>> _auditLogOptionsMock = new();
    private readonly Mock<IOptionsMonitor<AIAnalyticsOptions>> _analyticsOptionsMock = new();

    public AITrackingExtractionClientTests()
    {
        _auditLogOptionsMock.Setup(x => x.CurrentValue).Returns(new AIAuditLogOptions { Enabled = true });
        _analyticsOptionsMock.Setup(x => x.CurrentValue).Returns(new AIAnalyticsOptions { Enabled = true });

        var runtimeContext = new AIRuntimeContext([]);
        runtimeContext.SetValue(Constants.ContextKeys.ProfileId, Guid.NewGuid());
        runtimeContext.SetValue(Constants.ContextKeys.ProfileAlias, "test-extraction-profile");
        runtimeContext.SetValue(Constants.ContextKeys.ProviderId, "fake-extraction-provider");
        runtimeContext.SetValue(Constants.ContextKeys.ModelId, "test-model-1");
        _contextAccessorMock.Setup(x => x.Context).Returns(runtimeContext);

        _auditLogFactoryMock
            .Setup(x => x.Create(It.IsAny<AIAuditContext>(), It.IsAny<IReadOnlyDictionary<string, string>?>(), It.IsAny<Guid?>()))
            .Returns(new AIAuditLog { Id = Guid.NewGuid() });
        _auditLogServiceMock
            .Setup(x => x.QueueStartAuditLogAsync(It.IsAny<AIAuditLog>(), It.IsAny<CancellationToken>()))
            .Returns(ValueTask.CompletedTask);
    }

    private static AIExtractionRequest TwoFieldRequest() => new()
    {
        State = "Invoice INV-42, due 3 October 2026, total 1250.50",
        ReferenceDate = new DateOnly(2026, 12, 21),
        Fields =
        [
            new AITextExtractionField { Id = "InvoiceNumber", Instructions = "The invoice number" },
            new AINumberExtractionField { Id = "total", Instructions = "The invoice total" },
        ],
    };

    private static FakeExtractionClient AnsweringInvoice() => new(_ => new AIExtractionResponse
    {
        ModelId = "test-model-1",
        Answers = new Dictionary<string, AIExtractionAnswer>
        {
            ["InvoiceNumber"] = new AITextExtractionAnswer { Value = "INV-42", Confidence = 0.9 },
            ["total"] = new AINumberExtractionAnswer { Value = 1250.50m, NullProbability = 0.05 },
        },
    });

    [Fact]
    public async Task GetResponseAsync_HandsThePromptToTheAuditAsJsonText()
    {
        var captured = CaptureCompletedAudit();

        await CreateClient(AnsweringInvoice()).GetResponseAsync(TwoFieldRequest());

        var json = captured.Prompt!.Data.ShouldBeOfType<string>();
        json.ShouldSatisfyAllConditions(
            () => json.ShouldContain("\"state\":\"Invoice INV-42, due 3 October 2026, total 1250.50\"", Case.Sensitive),
            () => json.ShouldContain("\"referenceDate\":\"2026-12-21\"", Case.Sensitive),
            () => json.ShouldContain("{\"id\":\"InvoiceNumber\",\"kind\":\"text\",\"instructions\":\"The invoice number\"}", Case.Sensitive),
            () => json.ShouldContain("{\"id\":\"total\",\"kind\":\"number\",\"instructions\":\"The invoice total\"}", Case.Sensitive),
            () => json.ShouldNotContain("System."));
    }

    [Fact]
    public async Task GetResponseAsync_HandsTheAnswersToTheAuditAsJsonText()
    {
        var captured = CaptureCompletedAudit();

        await CreateClient(AnsweringInvoice()).GetResponseAsync(TwoFieldRequest());

        var json = captured.Response!.Data.ShouldBeOfType<string>();
        json.ShouldSatisfyAllConditions(
            () => json.ShouldContain("\"modelId\":\"test-model-1\"", Case.Sensitive),
            () => json.ShouldContain("\"InvoiceNumber\":{\"kind\":\"text\",\"value\":\"INV-42\",\"confidence\":0.9", Case.Sensitive),
            () => json.ShouldContain("\"total\":{\"kind\":\"number\",\"value\":1250.50", Case.Sensitive),
            () => json.ShouldContain("\"nullProbability\":0.05", Case.Sensitive),
            () => json.ShouldNotContain("System."));
    }

    [Fact]
    public async Task GetResponseAsync_WithADurationAndAListAnswer_RecordsTheUnitByNameAndEveryListValue()
    {
        var captured = CaptureCompletedAudit();
        var request = new AIExtractionRequest
        {
            State = "Two weeks, tags: red, blue",
            Fields =
            [
                new AIDurationExtractionField { Id = "length", Instructions = "How long", Unit = AIDurationUnit.Weeks },
                new AIListExtractionField { Id = "tags", Instructions = "The tags" },
            ],
        };
        var client = CreateClient(new FakeExtractionClient(_ => new AIExtractionResponse
        {
            Answers = new Dictionary<string, AIExtractionAnswer>
            {
                ["length"] = new AIDurationExtractionAnswer { Value = 2, Unit = AIDurationUnit.Weeks },
                ["tags"] = new AIListExtractionAnswer { Values = ["red", "blue"] },
            },
        }));

        await client.GetResponseAsync(request);

        var json = captured.Response!.Data.ShouldBeOfType<string>();
        json.ShouldSatisfyAllConditions(
            () => json.ShouldContain("\"unit\":\"weeks\"", Case.Sensitive),
            () => json.ShouldContain("\"values\":[\"red\",\"blue\"]", Case.Sensitive),
            () => json.ShouldNotContain("System."));
    }

    [Fact]
    public async Task GetResponseAsync_WhenTheInnerClientThrows_StillHasTheJsonPromptSnapshot()
    {
        AIAuditPrompt? prompt = null;
        _auditLogServiceMock
            .Setup(x => x.QueueRecordAuditLogFailureAsync(
                It.IsAny<AIAuditLog>(), It.IsAny<AIAuditPrompt?>(), It.IsAny<Exception>(), It.IsAny<CancellationToken>()))
            .Callback<AIAuditLog, AIAuditPrompt?, Exception, CancellationToken>((_, p, _, _) => prompt = p)
            .Returns(ValueTask.CompletedTask);
        var client = CreateClient(new FakeExtractionClient(_ => throw new InvalidOperationException("boom")));

        await Should.ThrowAsync<InvalidOperationException>(() => client.GetResponseAsync(TwoFieldRequest()));

        prompt!.Data.ShouldBeOfType<string>().ShouldContain("\"id\":\"InvoiceNumber\"", Case.Sensitive);
    }

    private AITrackingExtractionClient CreateClient(IAIExtractionClient inner) => new(
        inner,
        new AIOperationTracker(
            _contextAccessorMock.Object,
            TestOperationRecorders.Default(
                _auditLogServiceMock.Object,
                _auditLogFactoryMock.Object,
                _auditLogOptionsMock.Object,
                Mock.Of<IAIUsageRecordingService>(),
                Mock.Of<IAIUsageRecordFactory>(),
                _analyticsOptionsMock.Object),
            NullLogger<AIOperationTracker>.Instance));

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

    private sealed class CapturedAudit
    {
        public AIAuditPrompt? Prompt { get; set; }

        public AIAuditResponse? Response { get; set; }
    }
}
