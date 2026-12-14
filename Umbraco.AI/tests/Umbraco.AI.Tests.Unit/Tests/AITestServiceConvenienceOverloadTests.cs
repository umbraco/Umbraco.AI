using Moq;

using Umbraco.AI.Core.Tests;

using Xunit;

namespace Umbraco.AI.Tests.Unit.Tests;

/// <summary>
/// The short <see cref="IAITestService"/> overloads run with <see cref="AITestRunOverrides.None"/>, and a
/// call with an ID and a cancellation token (passed by position or by name) binds to them, not to the
/// obsolete overloads.
/// </summary>
public class AITestServiceConvenienceOverloadTests
{
    [Fact]
    public async Task RunTestAsync_WithAnIdAndToken_RunsWithNoOverrides()
    {
        var service = new Mock<IAITestService> { CallBase = true };
        var testId = Guid.NewGuid();
        using var cts = new CancellationTokenSource();

        await service.Object.RunTestAsync(testId, cts.Token);

        service.Verify(s => s.RunTestAsync(testId, AITestRunOverrides.None, null, cts.Token), Times.Once);
    }

    [Fact]
    public async Task RunTestAsync_WithANamedToken_RunsWithNoOverrides()
    {
        var service = new Mock<IAITestService> { CallBase = true };
        var testId = Guid.NewGuid();
        using var cts = new CancellationTokenSource();

        await service.Object.RunTestAsync(testId, cancellationToken: cts.Token);

        service.Verify(s => s.RunTestAsync(testId, AITestRunOverrides.None, null, cts.Token), Times.Once);
    }

    [Fact]
    public async Task RunTestBatchAsync_WithIdsAndToken_RunsWithNoOverrides()
    {
        var service = new Mock<IAITestService> { CallBase = true };
        Guid[] testIds = [Guid.NewGuid(), Guid.NewGuid()];
        using var cts = new CancellationTokenSource();

        await service.Object.RunTestBatchAsync(testIds, cts.Token);

        service.Verify(s => s.RunTestBatchAsync(testIds, AITestRunOverrides.None, cts.Token), Times.Once);
    }

    [Fact]
    public async Task RunTestsByTagsAsync_WithTagsAndToken_RunsWithNoOverrides()
    {
        var service = new Mock<IAITestService> { CallBase = true };
        string[] tags = ["smoke"];
        using var cts = new CancellationTokenSource();

        await service.Object.RunTestsByTagsAsync(tags, cts.Token);

        service.Verify(s => s.RunTestsByTagsAsync(tags, AITestRunOverrides.None, cts.Token), Times.Once);
    }
}
