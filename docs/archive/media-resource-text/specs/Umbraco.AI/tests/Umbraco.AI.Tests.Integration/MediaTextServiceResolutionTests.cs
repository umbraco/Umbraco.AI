// MT2 — Stored text stays in step with the file (real entry point: the service as composed)
// MT1 — A Media resource sends the file's text (the service resolves with its option binding)
//
// Mirrors ServiceResolutionTests: the registrations below are the ones T7 adds to the Core composer
// (UmbracoBuilderExtensions), so the builder keeps the two in step. Guessed: AIMediaTextService takes
// IMediaService; the repository is faked here because the table is covered by its own spec.
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Umbraco.AI.Core.FileProcessing;
using Umbraco.AI.Core.Media;
using Umbraco.Cms.Core.Services;

namespace Umbraco.AI.Tests.Integration;

public class MediaTextServiceResolutionTests : IDisposable
{
    private readonly ServiceProvider _serviceProvider;

    public MediaTextServiceResolutionTests()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Umbraco:AI:MediaText:MaxFileSizeBytes"] = "1234",
                ["Umbraco:AI:MediaText:MaxStoredCharacters"] = "5678",
            })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.Configure<AIMediaTextOptions>(configuration.GetSection("Umbraco:AI:MediaText"));
        services.AddSingleton(new Mock<IMediaService>().Object);
        services.AddSingleton(new Mock<IAIUmbracoMediaResolver>().Object);
        services.AddSingleton(new AIFileProcessingHandlerCollection(() => []));
        services.AddSingleton<IAIMediaTextRepository, FakeRepository>();
        services.AddSingleton<IAIMediaTextService, AIMediaTextService>();
        _serviceProvider = services.BuildServiceProvider();
    }

    public void Dispose() => _serviceProvider.Dispose();

    [Fact(Skip = "Pending")]
    public void TheMediaTextServiceResolvesWithItsWholeDependencyChain()
        => _serviceProvider.GetService<IAIMediaTextService>().ShouldNotBeNull();

    [Fact(Skip = "Pending")]
    public void TheMaxFileSizeBytesBindsFromTheMediaTextSection()
        => _serviceProvider.GetRequiredService<IOptions<AIMediaTextOptions>>().Value.MaxFileSizeBytes.ShouldBe(1234);

    [Fact(Skip = "Pending")]
    public void TheMaxStoredCharactersBindsFromTheMediaTextSection()
        => _serviceProvider.GetRequiredService<IOptions<AIMediaTextOptions>>().Value.MaxStoredCharacters.ShouldBe(5678);

    [Fact(Skip = "Pending")]
    public async Task AnUnknownMediaKeyResolvesToUnsupportedWithNothingStored()
    {
        var result = await _serviceProvider.GetRequiredService<IAIMediaTextService>().GetMediaTextAsync(Guid.NewGuid(), CancellationToken.None);

        result.Status.ShouldBe(AIMediaTextStatus.Unsupported);
    }

    private sealed class FakeRepository : IAIMediaTextRepository
    {
        public Task<AIMediaText?> GetByMediaKeyAsync(Guid mediaKey, CancellationToken cancellationToken = default)
            => Task.FromResult<AIMediaText?>(null);

        public Task UpsertAsync(AIMediaText row, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task DeleteByMediaKeysAsync(IEnumerable<Guid> mediaKeys, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
