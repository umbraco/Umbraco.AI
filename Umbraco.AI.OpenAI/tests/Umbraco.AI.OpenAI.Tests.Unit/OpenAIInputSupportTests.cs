// MT9 — Providers say which models read PDFs (AC2: OpenAI)

using Umbraco.AI.Core.Models;

namespace Umbraco.AI.OpenAI.Tests.Unit;

public class OpenAIInputSupportTests
{
    private static OpenAIChatCapability CreateCapability()
        => new(new OpenAIProvider(new Fakes.FakeProviderInfrastructure(), new Microsoft.Extensions.Caching.Memory.MemoryCache(new Microsoft.Extensions.Caching.Memory.MemoryCacheOptions())), logger: null);

    public class GivenAnOpenAIChatModelThatIsNotDeclared
    {
        [Theory]
        [InlineData("gpt-3.5-turbo")]
        [InlineData("gpt-4")]
        [InlineData("gpt-4-turbo-preview")]
        [InlineData("o1-mini")]
        [InlineData("o1-preview")]
        [InlineData("o3-mini")]
        [InlineData("some-future-model")]
        [InlineData("gpt-4o-audio-preview")]
        [InlineData("gpt-4o-search-preview")]
        [InlineData("gpt-4o-mini-search-preview")]
        [InlineData("gpt-4o-mini-audio-preview")]
        public void ItsInputSupportSaysNothingAboutPdfs(string modelId)
            => CreateCapability().GetInputSupport(modelId).Pdf.ShouldBeNull();
    }

    public class GivenAnOpenAIChatModelThatReadsPdfs
    {
        [Theory]
        [InlineData("gpt-4o")]
        [InlineData("gpt-4o-mini")]
        [InlineData("chatgpt-4o-latest")]
        [InlineData("gpt-4.1")]
        [InlineData("gpt-5")]
        [InlineData("gpt-5.6-sol")]
        [InlineData("gpt-6-luna")]
        [InlineData("o1")]
        [InlineData("o3")]
        [InlineData("o4-mini")]
        public void ItsInputSupportDeclaresPdfTrue(string modelId)
            => CreateCapability().GetInputSupport(modelId).Pdf.ShouldBe(true);

        [Fact]
        public void ItsInputSupportProjectsToInputPdfMetadata()
            => CreateCapability().GetInputSupport("gpt-4o").ToMetadata()[AIModelMetadataKeys.InputPdf].ShouldBe("true");
    }
}
