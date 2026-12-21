#pragma warning disable UMBRACOAI_DECISION // Exercises the experimental decision capability surface
#pragma warning disable MEAI001 // M.E.AI's decision types are experimental

// A provider client that rejects a request with ArgumentException (M.E.AI's OpenAIDecisionClient does for
// "no state and no contents") surfaces as InvalidRequest carrying the provider's own message, not Unknown.

using System.Text.Json;

using Microsoft.Extensions.AI;

using Umbraco.AI.Core.AuditLog;
using Umbraco.AI.Core.Providers.Errors;
using Umbraco.AI.Tests.Common.Fakes;

namespace Umbraco.AI.Tests.Unit.Decision;

public class DecisionProviderArgumentErrorTests
{
    private static DecisionRequest ATextRequest() => new([new BinaryDecisionQuestion("q", "Is it on brand?", "Yes", "No")])
    {
        State = JsonSerializer.SerializeToElement("text"),
    };

    private static async Task<AIProviderException> AskAsync(Exception providerFailure)
    {
        var harness = await DecisionTrackingAndChecksHarness.CreateAsync(
            new FakeDecisionClient(_ => throw providerFailure));

        return await Should.ThrowAsync<AIProviderException>(() => harness.Client.GetDecisionAsync(ATextRequest()));
    }

    public class GivenTheProviderThrowsAnArgumentException
    {
        [Fact]
        public async Task TheCategoryIsInvalidRequest()
        {
            var ex = await AskAsync(new ArgumentException("A request must provide state, contents, or both."));

            ex.Category.ShouldBe(AIProviderErrorCategory.InvalidRequest);
        }

        [Fact]
        public async Task TheMessageIsTheProvidersOwn()
        {
            var ex = await AskAsync(new ArgumentException("A request must provide state, contents, or both."));

            ex.UserMessage.ShouldBe("A request must provide state, contents, or both.");
        }

        [Fact]
        public async Task TheFailureIsRecordedOnce()
        {
            var harness = await DecisionTrackingAndChecksHarness.CreateAsync(
                new FakeDecisionClient(_ => throw new ArgumentException("A request must provide state, contents, or both.")));

            await Should.ThrowAsync<AIProviderException>(() => harness.Client.GetDecisionAsync(ATextRequest()));

            harness.AuditLogServiceMock.Verify(
                x => x.QueueRecordAuditLogFailureAsync(
                    It.IsAny<AIAuditLog>(), It.IsAny<AIAuditPrompt?>(), It.IsAny<Exception>(), It.IsAny<CancellationToken>()),
                Times.Once);
        }

        [Fact]
        public async Task AnArgumentNullExceptionIsTreatedTheSame()
        {
            var ex = await AskAsync(new ArgumentNullException(null, "A request must provide state, contents, or both."));

            ex.Category.ShouldBe(AIProviderErrorCategory.InvalidRequest);
        }
    }

    public class GivenTheProviderThrowsSomethingElse
    {
        [Fact]
        public async Task TheCategoryIsStillClassifiedNormally()
        {
            var ex = await AskAsync(new InvalidOperationException("boom"));

            ex.Category.ShouldBe(AIProviderErrorCategory.Unknown);
        }
    }
}
