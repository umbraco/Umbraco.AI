// MT9 — Providers say which models read PDFs (AC3: Google)

using Umbraco.AI.Core.Models;

namespace Umbraco.AI.Google.Tests.Unit;

public class GoogleInputSupportTests
{
    private static GoogleChatCapability CreateCapability()
        => new(new GoogleProvider(new Fakes.FakeProviderInfrastructure(), new Microsoft.Extensions.Caching.Memory.MemoryCache(new Microsoft.Extensions.Caching.Memory.MemoryCacheOptions())));

    public class GivenAGeminiModelThatIsNotDeclared
    {
        [Theory]
        [InlineData("gemini-pro")]
        [InlineData("gemini-1.0-pro")]
        [InlineData("gemini-2.5-flash-image")]
        [InlineData("gemini-2.5-flash-preview-tts")]
        [InlineData("gemini-2.5-flash-native-audio-preview")]
        [InlineData("gemini-2.5-computer-use-preview-10-2025")]
        [InlineData("some-future-model")]
        public void ItsInputSupportSaysNothingAboutPdfs(string modelId)
            => CreateCapability().GetInputSupport(modelId).Pdf.ShouldBeNull();
    }

    public class GivenAGeminiModelThatReadsPdfs
    {
        [Theory]
        [InlineData("gemini-1.5-pro")]
        [InlineData("gemini-1.5-flash")]
        [InlineData("gemini-2.0-flash")]
        [InlineData("gemini-2.5-pro")]
        [InlineData("gemini-2.5-flash")]
        [InlineData("gemini-2.5-flash-lite")]
        [InlineData("gemini-3-pro-preview")]
        [InlineData("gemini-3-flash-preview")]
        public void ItsInputSupportDeclaresPdfTrue(string modelId)
            => CreateCapability().GetInputSupport(modelId).Pdf.ShouldBe(true);

        [Fact]
        public void ItsInputSupportProjectsToInputPdfMetadata()
            => CreateCapability().GetInputSupport("gemini-2.5-pro").ToMetadata()[AIModelMetadataKeys.InputPdf].ShouldBe("true");
    }
}
