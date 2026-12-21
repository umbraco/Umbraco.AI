using System.Text.Json;

namespace Umbraco.AI.Core.Media;

internal static class AIUmbracoFileValue
{
    /// <summary>
    /// Gets the file path from an <c>umbracoFile</c> value, which is a plain path or image cropper JSON.
    /// </summary>
    internal static string? ExtractFilePath(string umbracoFile)
    {
        if (!umbracoFile.StartsWith('{'))
        {
            return umbracoFile;
        }

        try
        {
            using var doc = JsonDocument.Parse(umbracoFile);
            return doc.RootElement.TryGetProperty("src", out var srcProp) ? srcProp.GetString() : null;
        }
        catch (JsonException)
        {
            return umbracoFile;
        }
    }
}
