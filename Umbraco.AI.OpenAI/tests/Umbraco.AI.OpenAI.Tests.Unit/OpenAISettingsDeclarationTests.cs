using System.Reflection;
using System.Text.Json;

using Microsoft.Extensions.AI;
using Microsoft.Extensions.Caching.Memory;

using Umbraco.AI.Core.EditableModels;
using Umbraco.AI.Core.Models;
using Umbraco.AI.Core.Providers;
using Umbraco.AI.OpenAI.Tests.Unit.Fakes;

#pragma warning disable MEAI001 // IImageGenerator is experimental in M.E.AI
#pragma warning disable UMBRACOAI_IMAGEGEN // Covers the experimental image capability's declarations

namespace Umbraco.AI.OpenAI.Tests.Unit;

/// <summary>
/// What the capability declares per model, which is what the profile editor renders from. The predicates
/// behind it are covered elsewhere; this pins that both of them reach the declaration, and independently —
/// reasoning effort and temperature are supported by opposite sets of models, so a declaration that read
/// one predicate for both answers would look plausible and be wrong on every model.
/// </summary>
public class OpenAISettingsDeclarationTests
{
    [Fact]
    public void ReasoningEffortSchema_OffersExtendedLevelsAndDescribesFallback()
    {
        var field = typeof(OpenAIChatCapabilitySettings)
            .GetProperty(nameof(OpenAIChatCapabilitySettings.ReasoningEffort))!
            .GetCustomAttribute<AIFieldAttribute>()!;
        using var config = JsonDocument.Parse(field.EditorConfig!);
        var items = config.RootElement.EnumerateArray()
            .Single(item => item.GetProperty("alias").GetString() == "items")
            .GetProperty("value").EnumerateArray().Select(item => item.GetString()).ToArray();

        items.ShouldBe(["none", "minimal", "low", "medium", "high", "xhigh", "max"]);
        field.Description!.ShouldContain("Extended levels fall back to high");
    }

    [Theory]
    [InlineData(typeof(OpenAIChatCapabilitySettings), nameof(OpenAIChatCapabilitySettings.ReasoningEffort))]
    [InlineData(typeof(OpenAIImageCapabilitySettings), nameof(OpenAIImageCapabilitySettings.Quality))]
    [InlineData(typeof(OpenAIImageCapabilitySettings), nameof(OpenAIImageCapabilitySettings.Style))]
    public void SingleChoiceSettings_UseTheSingleChoiceDropdown(Type settings, string property)
    {
        // CMS 19's plain Dropdown UI is always multi-select; single choice is its own UI alias.
        var field = settings.GetProperty(property)!.GetCustomAttribute<AIFieldAttribute>()!;

        field.EditorUiAlias.ShouldBe("Umb.PropertyEditorUi.Dropdown.Single");
    }

    [Theory]
    [InlineData("o3-mini")]
    [InlineData("gpt-5.6")]
    [InlineData("gpt-6-luna")]
    [InlineData("gpt-6-luna-2026-09-01")]
    public void GetSettingsSupport_ReasoningModel_DeclaresTheSamplingGroupUnsupportedOnly(string modelId)
    {
        var metadata = CreateCapability().GetSettingsSupport(modelId).ToMetadata();

        // The whole group, not just the field the editor renders: core strips exactly what is declared,
        // and these models reject top_p and the penalties too.
        metadata[AIModelMetadataKeys.ProfileSettingsUnsupported].ShouldBe("temperature,topP,topK,frequencyPenalty,presencePenalty");
        metadata.ContainsKey(AIModelMetadataKeys.CapabilitySettingsUnsupported).ShouldBeFalse();
    }

    [Theory]
    [InlineData("gpt-4o")]
    [InlineData("chatgpt-4o-latest")]
    public void GetSettingsSupport_SamplingModel_DeclaresReasoningEffortUnsupportedOnly(string modelId)
    {
        var metadata = CreateCapability().GetSettingsSupport(modelId).ToMetadata();

        metadata[AIModelMetadataKeys.CapabilitySettingsUnsupported].ShouldBe("reasoningEffort");
        metadata.ContainsKey(AIModelMetadataKeys.ProfileSettingsUnsupported).ShouldBeFalse();
    }

    [Fact]
    public void GetSettingsSupport_UnknownModel_DeclaresBothUnsupported()
    {
        // Both predicates are allow-lists that fail safe, so a model released after this package ships
        // hides each setting rather than offering one the model may reject.
        var metadata = CreateCapability().GetSettingsSupport("gpt-6").ToMetadata();

        metadata[AIModelMetadataKeys.CapabilitySettingsUnsupported].ShouldBe("reasoningEffort");
        metadata[AIModelMetadataKeys.ProfileSettingsUnsupported].ShouldBe("temperature,topP,topK,frequencyPenalty,presencePenalty");
    }

    [Fact]
    public void ImageGetSettingsSupport_DallE3_DeclaresNothing()
    {
        // Style is a DALL·E 3 feature, so it is the one family where the field should render.
        CreateImageCapability().GetSettingsSupport("dall-e-3").ToMetadata().ShouldBeEmpty();
    }

    [Theory]
    [InlineData("gpt-image-1")]
    [InlineData("dall-e-2")]
    [InlineData("some-future-image-model")]
    public void ImageGetSettingsSupport_ModelWithoutStyle_DeclaresStyleUnsupported(string modelId)
    {
        var metadata = CreateImageCapability().GetSettingsSupport(modelId).ToMetadata();

        metadata[AIModelMetadataKeys.CapabilitySettingsUnsupported].ShouldBe("style");
        // Quality applies to every family, just with different values, so it is never declared unsupported —
        // the per-request gate handles the vocabulary difference.
        metadata[AIModelMetadataKeys.CapabilitySettingsUnsupported].ShouldNotContain("quality");
    }

    [Theory]
    [InlineData("text-embedding-3-small")]
    [InlineData("text-embedding-3-large")]
    public void EmbeddingGetSettingsSupport_ModelWithShortening_DeclaresNothing(string modelId)
    {
        CreateEmbeddingCapability().GetSettingsSupport(modelId).ToMetadata().ShouldBeEmpty();
    }

    [Theory]
    [InlineData("text-embedding-ada-002")]
    [InlineData("text-embedding-4-experimental")]
    public void EmbeddingGetSettingsSupport_ModelWithoutShortening_DeclaresDimensionsUnsupported(string modelId)
    {
        // ada-002 predates shortened embeddings. An unrecognised model is treated the same way, so a value
        // is dropped rather than risking a rejected request — the same failure direction as sampling.
        CreateEmbeddingCapability()
            .GetSettingsSupport(modelId)
            .ToMetadata()[AIModelMetadataKeys.ProfileSettingsUnsupported]
            .ShouldBe("dimensions");
    }

    private static OpenAIEmbeddingCapability CreateEmbeddingCapability()
        => new(new OpenAIProvider(new FakeProviderInfrastructure(), new MemoryCache(new MemoryCacheOptions())));

    private static OpenAIChatCapability CreateCapability()
        => new(
            new OpenAIProvider(new FakeProviderInfrastructure(), new MemoryCache(new MemoryCacheOptions())),
            logger: null);

    [Fact]
    public async Task ImageCreateGenerator_NoModelId_UsesALiveDefaultModel()
    {
        // A direct caller that omits the model gets the default. gpt-image-1 was the default until OpenAI
        // shut it down, which left those callers on a model that no longer answers.
        IAIImageGeneratorCapability capability = CreateImageCapability();

        var generator = await capability.CreateGeneratorAsync(new OpenAIProviderSettings { ApiKey = "test-key" });

        generator.GetService<ImageGeneratorMetadata>().ShouldNotBeNull().DefaultModelId.ShouldBe("gpt-image-2.6-sunburst");
    }

    private static OpenAIImageGeneratorCapability CreateImageCapability()
        => new(
            new OpenAIProvider(new FakeProviderInfrastructure(), new MemoryCache(new MemoryCacheOptions())),
            logger: null);
}
