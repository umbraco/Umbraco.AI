using Microsoft.Extensions.AI;

using Umbraco.AI.Core.Embeddings;
using Umbraco.AI.Core.Providers.Errors;
using Umbraco.AI.Tests.Common.Fakes;

namespace Umbraco.AI.Tests.Unit.Middleware;

public class AIErrorClassifyingEmbeddingGeneratorTests
{
    [Fact]
    public async Task GenerateAsync_OnRealCancellation_RethrowsUntouched()
    {
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        var generator = CreateGenerator(new OperationCanceledException(cts.Token));

        await Should.ThrowAsync<OperationCanceledException>(
            () => generator.GenerateAsync(["hello"], cancellationToken: cts.Token));
    }

    [Fact]
    public async Task GenerateAsync_OnTimeoutManifestingAsTaskCanceled_ClassifiesIt()
    {
        // HttpClient reports its own request timeout as a TaskCanceledException even though the
        // caller's token was never signalled, so it must be classified as a provider error and
        // not be mistaken for the caller cancelling.
        var generator = CreateGenerator(new TaskCanceledException("A task was canceled.", new TimeoutException()));

        var thrown = await Should.ThrowAsync<AIProviderException>(
            () => generator.GenerateAsync(["hello"], cancellationToken: CancellationToken.None));

        thrown.Category.ShouldBe(AIProviderErrorCategory.Transient);
    }

    private static AIErrorClassifyingEmbeddingGenerator CreateGenerator(Exception exception)
    {
        var inner = new Mock<IEmbeddingGenerator<string, Embedding<float>>>();
        inner
            .Setup(x => x.GenerateAsync(
                It.IsAny<IEnumerable<string>>(),
                It.IsAny<EmbeddingGenerationOptions?>(),
                It.IsAny<CancellationToken>()))
            .ThrowsAsync(exception);

        return new AIErrorClassifyingEmbeddingGenerator(inner.Object, new FakeAIProvider());
    }
}
