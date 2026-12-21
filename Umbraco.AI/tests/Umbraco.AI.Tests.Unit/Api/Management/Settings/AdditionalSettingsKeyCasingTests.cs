using System.Text.Json;

using Umbraco.AI.Web.Api.Management.Settings.Models;

namespace Umbraco.AI.Tests.Unit.Api.Management.Settings;

public class AdditionalSettingsKeyCasingTests
{
    // Mirrors the naming policies the Management API applies (see UmbracoAIUmbracoBuilderExtensions.AddJsonOptions).
    private static readonly JsonSerializerOptions ApiOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DictionaryKeyPolicy = JsonNamingPolicy.CamelCase,
    };

    [Fact]
    public void Response_WritesAdditionalKeysExactly()
    {
        var model = new SettingsResponseModel
        {
            Additional = new Dictionary<string, object?> { ["Test.Wire.Enabled"] = false },
        };

        using var doc = JsonDocument.Parse(JsonSerializer.Serialize(model, ApiOptions));

        doc.RootElement.GetProperty("additional").TryGetProperty("Test.Wire.Enabled", out _).ShouldBeTrue();
    }

    [Fact]
    public void Request_ReadsAdditionalKeysExactly()
    {
        var model = JsonSerializer.Deserialize<UpdateSettingsRequestModel>(
            "{\"additional\":{\"Test.Wire.Enabled\":true}}", ApiOptions)!;

        model.Additional!.ShouldContainKey("Test.Wire.Enabled");
    }

    [Fact]
    public void Response_WritesStringNumberAndNullValues()
    {
        var model = new SettingsResponseModel
        {
            Additional = new Dictionary<string, object?>
            {
                ["Test.Text"] = "hello",
                ["Test.Number"] = 42,
                ["Test.Nothing"] = null,
            },
        };

        using var doc = JsonDocument.Parse(JsonSerializer.Serialize(model, ApiOptions));
        var additional = doc.RootElement.GetProperty("additional");

        additional.GetProperty("Test.Text").GetString().ShouldBe("hello");
        additional.GetProperty("Test.Number").GetInt32().ShouldBe(42);
        additional.GetProperty("Test.Nothing").ValueKind.ShouldBe(JsonValueKind.Null);
    }
}
