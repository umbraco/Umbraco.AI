// MT9 — Providers say which models read PDFs (AC1: Anthropic)
//
// Model ids are examples of PDF-capable Claude families; adjust to the families the capability matches.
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

    public class GivenAnAnthropicChatModelThatReadsPdfs
    {
        [Theory(Skip = "Pending")]
        [InlineData("claude-sonnet-4-6")]
        [InlineData("claude-opus-4-8")]
        [InlineData("claude-haiku-4-5-20251001")]
        public void ItsInputSupportDeclaresPdfTrue(string modelId)
            => CreateCapability().GetInputSupport(modelId).Pdf.ShouldBe(true);

        [Fact(Skip = "Pending")]
        public void ItsInputSupportProjectsToInputPdfMetadata()
            => CreateCapability().GetInputSupport("claude-sonnet-4-6").ToMetadata()[AIModelMetadataKeys.InputPdf].ShouldBe("true");
    }
}
