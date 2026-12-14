using System.Drawing;
using Microsoft.Extensions.AI;
using Umbraco.AI.Core.Models;
using Umbraco.AI.Core.Providers;
using Umbraco.AI.Tests.Common.Fakes;

#pragma warning disable MEAI001 // ISpeechToTextClient / IImageGenerator are experimental in M.E.AI
#pragma warning disable UMBRACOAI_IMAGEGEN // Exercises the experimental image-generation capability

namespace Umbraco.AI.Tests.Unit.Providers;

/// <summary>
/// A caller that passes no model ID gets the provider's default model, so the capability base must judge
/// the request on <see cref="AICapabilityBase.DefaultModelId"/> rather than on nothing.
/// </summary>
public class DefaultModelDeclaredSettingsTests
{
    private const string Restricted = "default-restricted";
    private static readonly FakeProviderSettings Settings = new();

    private static readonly AIModelSettingsSupport RestrictsEverything = new()
    {
        UnsupportedProfileSettings =
        [
            .. AIProfileSettingKeys.Sampling,
            AIProfileSettingKeys.Dimensions,
            AIProfileSettingKeys.Language,
            AIProfileSettingKeys.MediaType,
        ],
    };

    private static AIModelSettingsSupport SupportFor(string modelId)
        => modelId == Restricted ? RestrictsEverything : AIModelSettingsSupport.Default;

    [Fact]
    public async Task Chat_NoModelId_DefaultModelsUnsupportedSettingsAreRemoved()
    {
        var recorder = new FakeChatClient();
        var capability = new DefaultingChatCapability(recorder, Restricted);

        var client = await ((IAIChatCapability)capability).CreateClientAsync(Settings, null, CancellationToken.None);
        await client.GetResponseAsync("hi", new ChatOptions { Temperature = 0.5f });

        recorder.ReceivedOptions.ShouldHaveSingleItem()!.Temperature.ShouldBeNull();
    }

    [Fact]
    public async Task Chat_NonGenericBase_NoModelId_DefaultModelsUnsupportedSettingsAreRemoved()
    {
        var recorder = new FakeChatClient();
        var capability = new DefaultingNonGenericChatCapability(recorder, Restricted);

        var client = await ((IAIChatCapability)capability).CreateClientAsync(null, null, CancellationToken.None);
        await client.GetResponseAsync("hi", new ChatOptions { Temperature = 0.5f });

        recorder.ReceivedOptions.ShouldHaveSingleItem()!.Temperature.ShouldBeNull();
    }

    [Fact]
    public async Task Chat_ExplicitModelId_WinsOverTheDefault()
    {
        var recorder = new FakeChatClient();
        var capability = new DefaultingChatCapability(recorder, Restricted);

        var client = await ((IAIChatCapability)capability).CreateClientAsync(Settings, "other-model", CancellationToken.None);
        await client.GetResponseAsync("hi", new ChatOptions { Temperature = 0.5f });

        recorder.ReceivedOptions.ShouldHaveSingleItem()!.Temperature.ShouldBe(0.5f);
    }

    [Fact]
    public async Task Chat_NullDefaultModelId_LeavesOptionsUntouched()
    {
        var recorder = new FakeChatClient();
        var capability = new DefaultingChatCapability(recorder, defaultModelId: null);

        var client = await ((IAIChatCapability)capability).CreateClientAsync(Settings, null, CancellationToken.None);
        await client.GetResponseAsync("hi", new ChatOptions { Temperature = 0.5f });

        recorder.ReceivedOptions.ShouldHaveSingleItem()!.Temperature.ShouldBe(0.5f);
    }

    [Fact]
    public async Task Chat_CapabilitySettings_NoModelId_AreAppliedForTheDefaultModel()
    {
        var capability = new DefaultingChatCapabilityWithSettings(new FakeChatClient(), Restricted);

        var client = await ((IAIChatCapability)capability)
            .CreateClientAsync(Settings, new FakeCapabilitySettings(), null, CancellationToken.None);
        await client.GetResponseAsync("hi");

        capability.SeenModelIds.ShouldHaveSingleItem().ShouldBe(Restricted);
    }

    [Fact]
    public async Task Embedding_NoModelId_DefaultModelsUnsupportedSettingsAreRemoved()
    {
        var recorder = new FakeEmbeddingGenerator();
        var capability = new DefaultingEmbeddingCapability(recorder, Restricted);

        var generator = await ((IAIEmbeddingCapability)capability).CreateGeneratorAsync(Settings, null, CancellationToken.None);
        await generator.GenerateAsync(["hello"], new EmbeddingGenerationOptions { Dimensions = 256 });

        recorder.ReceivedOptions.ShouldHaveSingleItem()!.Dimensions.ShouldBeNull();
    }

    [Fact]
    public async Task SpeechToText_NoModelId_DefaultModelsUnsupportedSettingsAreRemoved()
    {
        var recorder = new FakeSpeechToTextClient();
        var capability = new DefaultingSpeechToTextCapability(recorder, Restricted);

        var client = await ((IAISpeechToTextCapability)capability).CreateClientAsync(Settings, null, CancellationToken.None);
        await client.GetTextAsync(new MemoryStream([1, 2, 3]), new SpeechToTextOptions { SpeechLanguage = "en" });

        recorder.ReceivedOptions.ShouldHaveSingleItem()!.SpeechLanguage.ShouldBeNull();
    }

    [Fact]
    public async Task Image_NoModelId_DefaultModelsUnsupportedSettingsAreRemoved()
    {
        var recorder = new FakeImageGenerator();
        var capability = new DefaultingImageCapability(recorder, Restricted);

        var generator = await ((IAIImageGeneratorCapability)capability).CreateGeneratorAsync(Settings, null, CancellationToken.None);
        await generator.GenerateAsync(
            new ImageGenerationRequest { Prompt = "a cat" },
            new ImageGenerationOptions { MediaType = "image/png", ImageSize = new Size(1024, 1024) });

        var options = recorder.ReceivedOptions.ShouldHaveSingleItem();
        options!.MediaType.ShouldBeNull();
        options.ImageSize.ShouldNotBeNull();
    }

    private sealed class FakeCapabilitySettings;

    private sealed class DefaultingChatCapability(IChatClient inner, string? defaultModelId)
        : AIChatCapabilityBase<FakeProviderSettings>(new FakeAIProvider())
    {
        protected override string? DefaultModelId => defaultModelId;

        public override AIModelSettingsSupport GetSettingsSupport(string modelId) => SupportFor(modelId);

        protected override Task<IReadOnlyList<AIModelDescriptor>> GetModelsAsync(
            FakeProviderSettings settings,
            CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<AIModelDescriptor>>([]);

        protected override IChatClient CreateClient(FakeProviderSettings settings, string? modelId) => inner;
    }

    private sealed class DefaultingNonGenericChatCapability(IChatClient inner, string defaultModelId)
        : AIChatCapabilityBase(new FakeAIProvider())
    {
        protected override string? DefaultModelId => defaultModelId;

        public override AIModelSettingsSupport GetSettingsSupport(string modelId) => SupportFor(modelId);

        protected override Task<IReadOnlyList<AIModelDescriptor>> GetModelsAsync(
            CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<AIModelDescriptor>>([]);

        protected override IChatClient CreateClient(string? modelId) => inner;
    }

    private sealed class DefaultingChatCapabilityWithSettings(IChatClient inner, string defaultModelId)
        : AIChatCapabilityBase<FakeProviderSettings, FakeCapabilitySettings>(new FakeAIProvider())
    {
        public List<string?> SeenModelIds { get; } = [];

        protected override string? DefaultModelId => defaultModelId;

        protected override Task<IReadOnlyList<AIModelDescriptor>> GetModelsAsync(
            FakeProviderSettings settings,
            CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<AIModelDescriptor>>([]);

        protected override IChatClient CreateClient(FakeProviderSettings settings, string? modelId) => inner;

        protected override void ApplyCapabilitySettings(
            FakeCapabilitySettings capabilitySettings,
            string? modelId,
            ChatOptions options)
            => SeenModelIds.Add(modelId);
    }

    private sealed class DefaultingEmbeddingCapability(
        IEmbeddingGenerator<string, Embedding<float>> inner,
        string defaultModelId)
        : AIEmbeddingCapabilityBase<FakeProviderSettings>(new FakeAIProvider())
    {
        protected override string? DefaultModelId => defaultModelId;

        public override AIModelSettingsSupport GetSettingsSupport(string modelId) => SupportFor(modelId);

        protected override Task<IReadOnlyList<AIModelDescriptor>> GetModelsAsync(
            FakeProviderSettings settings,
            CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<AIModelDescriptor>>([]);

        protected override IEmbeddingGenerator<string, Embedding<float>> CreateGenerator(
            FakeProviderSettings settings,
            string? modelId)
            => inner;
    }

    private sealed class DefaultingSpeechToTextCapability(ISpeechToTextClient inner, string defaultModelId)
        : AISpeechToTextCapabilityBase<FakeProviderSettings>(new FakeAIProvider())
    {
        protected override string? DefaultModelId => defaultModelId;

        public override AIModelSettingsSupport GetSettingsSupport(string modelId) => SupportFor(modelId);

        protected override Task<IReadOnlyList<AIModelDescriptor>> GetModelsAsync(
            FakeProviderSettings settings,
            CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<AIModelDescriptor>>([]);

        protected override ISpeechToTextClient CreateClient(FakeProviderSettings settings, string? modelId) => inner;
    }

    private sealed class DefaultingImageCapability(IImageGenerator inner, string defaultModelId)
        : AIImageGeneratorCapabilityBase<FakeProviderSettings>(new FakeAIProvider())
    {
        protected override string? DefaultModelId => defaultModelId;

        public override AIModelSettingsSupport GetSettingsSupport(string modelId) => SupportFor(modelId);

        protected override Task<IReadOnlyList<AIModelDescriptor>> GetModelsAsync(
            FakeProviderSettings settings,
            CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<AIModelDescriptor>>([]);

        protected override IImageGenerator CreateGenerator(FakeProviderSettings settings, string? modelId) => inner;
    }
}
