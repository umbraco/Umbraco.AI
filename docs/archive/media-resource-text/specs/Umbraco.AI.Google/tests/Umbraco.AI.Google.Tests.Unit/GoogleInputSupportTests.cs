// MT9 — Providers say which models read PDFs (AC3: Google)
//
// Model ids are examples of Gemini models that take PDFs as inline data; adjust to the predicate the
// capability uses. Guessed: GoogleChatCapability is built from a GoogleProvider(infrastructure, cache),
// the same way the OpenAI tests build theirs.
using Microsoft.Extensions.Caching.Memory;
using Umbraco.AI.Core.Models;
using Umbraco.AI.Google.Tests.Unit.Fakes;

namespace Umbraco.AI.Google.Tests.Unit;

public class GoogleInputSupportTests
{
    private static GoogleChatCapability CreateCapability()
        => new(new GoogleProvider(new FakeProviderInfrastructure(), new MemoryCache(new MemoryCacheOptions())));

    public class GivenAGoogleChatModelThatReadsPdfs
    {
        [Theory(Skip = "Pending")]
        [InlineData("gemini-2.5-pro")]
        [InlineData("gemini-2.5-flash")]
        public void ItsInputSupportDeclaresPdfTrue(string modelId)
            => CreateCapability().GetInputSupport(modelId).Pdf.ShouldBe(true);

        [Fact(Skip = "Pending")]
        public void ItsInputSupportProjectsToInputPdfMetadata()
            => CreateCapability().GetInputSupport("gemini-2.5-pro").ToMetadata()[AIModelMetadataKeys.InputPdf].ShouldBe("true");
    }
}
