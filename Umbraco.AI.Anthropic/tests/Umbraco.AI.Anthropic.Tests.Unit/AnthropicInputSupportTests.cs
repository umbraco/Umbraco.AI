// MT9 — Providers say which models read PDFs (AC1: Anthropic)

using Microsoft.Extensions.Caching.Memory;

using Umbraco.AI.Anthropic.Tests.Unit.Fakes;
using Umbraco.AI.Core.Models;

namespace Umbraco.AI.Anthropic.Tests.Unit;

public class AnthropicInputSupportTests
{
    private static AnthropicChatCapability CreateCapability()
        => new(
            new AnthropicProvider(new FakeProviderInfrastructure(), new MemoryCache(new MemoryCacheOptions())),
            logger: null);

    public class GivenAnAnthropicChatModelThatIsNotDeclared
    {
        [Theory]
        [InlineData("claude-3-haiku-20240307")]
        [InlineData("claude-3-opus-20240229")]
        [InlineData("some-future-model")]
        public void ItsInputSupportSaysNothingAboutPdfs(string modelId)
            => CreateCapability().GetInputSupport(modelId).Pdf.ShouldBeNull();
    }

    public class GivenAnAnthropicChatModelThatReadsPdfs
    {
        [Theory]
        [InlineData("claude-sonnet-4-6")]
        [InlineData("claude-opus-4-8")]
        [InlineData("claude-haiku-4-5-20251001")]
        [InlineData("claude-3-5-sonnet-20241022")]
        [InlineData("claude-sonnet-5-5")]
        public void ItsInputSupportDeclaresPdfTrue(string modelId)
            => CreateCapability().GetInputSupport(modelId).Pdf.ShouldBe(true);

        [Fact]
        public void ItsInputSupportProjectsToInputPdfMetadata()
            => CreateCapability().GetInputSupport("claude-sonnet-4-6").ToMetadata()[AIModelMetadataKeys.InputPdf].ShouldBe("true");
    }
}
