#pragma warning disable UMBRACOAI_DECISION // Exercises the experimental decision capability surface
#pragma warning disable MEAI001 // M.E.AI's decision types are experimental

// DEC-4 (AC2, AC3) — a provider that can't take images fails as InvalidRequest; other errors keep
// their category. Through the real factory pipeline (DecisionTrackingAndChecksHarness).

using System.Net;
using System.Text.Json;

using Microsoft.Extensions.AI;

using Umbraco.AI.Core.Providers.Errors;
using Umbraco.AI.Tests.Common.Fakes;

namespace Umbraco.AI.Tests.Unit.Decision;

public class DecisionContentsErrorTests
{
    private static DecisionRequest WithAnImage() => new([new BinaryDecisionQuestion("q", "Is it on brand?", "Yes", "No")])
    {
        State = JsonSerializer.SerializeToElement("text"),
        Contents = [new DataContent(new byte[] { 1, 2, 3 }, "image/png")],
    };

    private static async Task<AIProviderException> AskAsync(Exception providerFailure)
    {
        var harness = await DecisionTrackingAndChecksHarness.CreateAsync(
            new FakeDecisionClient(_ => throw providerFailure));

        return await Should.ThrowAsync<AIProviderException>(() => harness.Client.GetDecisionAsync(WithAnImage()));
    }

    // AC1
    public class GivenAProviderThatAcceptsImages
    {
        [Fact]
        public async Task TheProviderReceivesBothImagesUnchanged()
        {
            var first = new DataContent(new byte[] { 1, 2, 3 }, "image/png");
            var second = new DataContent(new byte[] { 4, 5, 6 }, "image/png");
            var inner = new FakeDecisionClient();
            var harness = await DecisionTrackingAndChecksHarness.CreateAsync(inner);

            await harness.Client.GetDecisionAsync(new DecisionRequest([new BinaryDecisionQuestion("q", "Is it on brand?", "Yes", "No")])
            {
                State = JsonSerializer.SerializeToElement("text"),
                Contents = [first, second],
            });

            inner.ReceivedRequests.Single().Request.Contents.ShouldBe([first, second]);
        }
    }

    // AC2
    public class GivenAProviderThatCannotTakeImages
    {
        [Fact]
        public async Task TheCategoryIsInvalidRequest()
        {
            var ex = await AskAsync(new NotSupportedException("TypeSafe Jev doesn't accept images"));

            ex.Category.ShouldBe(AIProviderErrorCategory.InvalidRequest);
        }

        [Fact]
        public async Task TheMessageIsTheProvidersOwn()
        {
            var ex = await AskAsync(new NotSupportedException("TypeSafe Jev doesn't accept images"));

            ex.UserMessage.ShouldBe("TypeSafe Jev doesn't accept images");
        }
    }

    // A NotSupportedException on a text-only request is not "can't take images": it is classified normally.
    public class GivenATextOnlyRequestThatTheProviderRejectsAsNotSupported
    {
        [Fact]
        public async Task TheCategoryIsNotInvalidRequest()
        {
            var harness = await DecisionTrackingAndChecksHarness.CreateAsync(
                new FakeDecisionClient(_ => throw new NotSupportedException("bug in the adapter")));

            var ex = await Should.ThrowAsync<AIProviderException>(() => harness.Client.GetDecisionAsync(
                new DecisionRequest([new BinaryDecisionQuestion("q", "Is it on brand?", "Yes", "No")])
                {
                    State = JsonSerializer.SerializeToElement("text"),
                }));

            ex.Category.ShouldBe(AIProviderErrorCategory.Unknown);
        }
    }

    // AC3
    public class GivenAProviderThatIsRateLimited
    {
        [Fact]
        public async Task TheCategoryIsStillRateLimited()
        {
            var ex = await AskAsync(new HttpRequestException("Too many requests", null, HttpStatusCode.TooManyRequests));

            ex.Category.ShouldBe(AIProviderErrorCategory.RateLimited);
        }
    }
}
