// MT9 — Providers say which models read PDFs (AC2: OpenAI)
//
// Model ids are examples of models that take file input on the Responses API; adjust to the predicate
// the capability uses.
using Microsoft.Extensions.Caching.Memory;
using Umbraco.AI.Core.Models;
using Umbraco.AI.OpenAI.Tests.Unit.Fakes;

namespace Umbraco.AI.OpenAI.Tests.Unit;

public class OpenAIInputSupportTests
{
    private static OpenAIChatCapability CreateCapability()
        => new(
            new OpenAIProvider(new FakeProviderInfrastructure(), new MemoryCache(new MemoryCacheOptions())),
            logger: null);

    public class GivenAnOpenAIChatModelThatReadsPdfs
    {
        [Theory(Skip = "Pending")]
        [InlineData("gpt-4o")]
        [InlineData("gpt-5.6")]
        public void ItsInputSupportDeclaresPdfTrue(string modelId)
            => CreateCapability().GetInputSupport(modelId).Pdf.ShouldBe(true);

        [Fact(Skip = "Pending")]
        public void ItsInputSupportProjectsToInputPdfMetadata()
            => CreateCapability().GetInputSupport("gpt-4o").ToMetadata()[AIModelMetadataKeys.InputPdf].ShouldBe("true");
    }
}
