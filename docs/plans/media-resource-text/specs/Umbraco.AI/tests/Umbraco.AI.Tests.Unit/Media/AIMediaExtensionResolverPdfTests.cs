// MT1 — A Media resource sends the file's text (AC2: .pdf resolves to a readable type)
using Umbraco.AI.Core.Media;

namespace Umbraco.AI.Tests.Unit.Media;

public class AIMediaExtensionResolverPdfTests
{
    public class GivenAPdfExtension
    {
        [Theory(Skip = "Pending")]
        [InlineData(".pdf")]
        [InlineData(".PDF")]
        public void ItResolvesToApplicationPdf(string extension)
        {
            AIMediaExtensionResolver.TryGetMediaType(extension, out var mediaType);

            mediaType.ShouldBe("application/pdf");
        }
    }
}
