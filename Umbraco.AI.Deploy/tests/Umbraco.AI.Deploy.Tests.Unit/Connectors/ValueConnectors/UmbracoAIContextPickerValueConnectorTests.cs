using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Tasks;

using Moq;

using Shouldly;

using Umbraco.AI.Deploy.Connectors.ValueConnectors;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Deploy;
using Umbraco.Cms.Core.Models;

using Xunit;

namespace Umbraco.AI.Deploy.Tests.Unit.Connectors.ValueConnectors;

// Real entry points: the connector's public ToArtifactAsync / FromArtifactAsync.
public class UmbracoAIContextPickerValueConnectorTests
{
    private static readonly Guid First = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid Second = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private readonly UmbracoAIContextPickerValueConnector _connector = new();
    private readonly IPropertyType _propertyType = Mock.Of<IPropertyType>();
    private readonly IContextCache _contextCache = Mock.Of<IContextCache>();

    public UmbracoAIContextPickerValueConnectorTests()
    {
        // The component registers this at startup; the parser is static and idempotent to register
        UdiParser.RegisterUdiType(UmbracoAIConstants.UdiEntityType.Context, UdiType.GuidUdi);
    }

    private static string Udi(Guid id) => new GuidUdi(UmbracoAIConstants.UdiEntityType.Context, id).ToString();

    private async Task<(string? Artifact, List<ArtifactDependency> Dependencies)> ExportAsync(object? value)
    {
        var dependencies = new List<ArtifactDependency>();
        var artifact = await _connector.ToArtifactAsync(value, _propertyType, dependencies, _contextCache);
        return (artifact, dependencies);
    }

    private Task<object?> ImportAsync(string? value)
        => _connector.FromArtifactAsync(value, _propertyType, null, _contextCache);

    private static string[] Parse(object? json) => JsonSerializer.Deserialize<string[]>((string)json!)!;

    #region ToArtifactAsync

    [Fact]
    public async Task Export_SingleGuid_ReturnsUdiAndOneMatchDependency()
    {
        var (artifact, dependencies) = await ExportAsync(First.ToString());

        artifact.ShouldBe(Udi(First));
        dependencies.Count.ShouldBe(1);
        dependencies[0].Udi.ToString().ShouldBe(Udi(First));
        dependencies[0].Mode.ShouldBe(ArtifactDependencyMode.Match);
    }

    [Fact]
    public async Task Export_JsonArrayString_ReturnsUdiArrayInOrderWithOneMatchDependencyEach()
    {
        var (artifact, dependencies) = await ExportAsync($"[\"{Second}\",\"{First}\"]");

        Parse(artifact).ShouldBe([Udi(Second), Udi(First)]);
        dependencies.Select(d => d.Udi.ToString()).ShouldBe([Udi(Second), Udi(First)]);
        dependencies.ShouldAllBe(d => d.Mode == ArtifactDependencyMode.Match);
    }

    [Fact]
    public async Task Export_JsonArrayNode_ReturnsUdiArrayInOrderWithOneMatchDependencyEach()
    {
        var (artifact, dependencies) = await ExportAsync(new JsonArray(First.ToString(), Second.ToString()));

        Parse(artifact).ShouldBe([Udi(First), Udi(Second)]);
        dependencies.Select(d => d.Udi.ToString()).ShouldBe([Udi(First), Udi(Second)]);
        dependencies.ShouldAllBe(d => d.Mode == ArtifactDependencyMode.Match);
    }

    [Fact]
    public async Task Export_StringList_ReturnsUdiArrayInOrderWithOneMatchDependencyEach()
    {
        // A multiple picker inside a block reaches the connector as List<string>
        var (artifact, dependencies) = await ExportAsync(new List<string> { Second.ToString(), First.ToString() });

        Parse(artifact).ShouldBe([Udi(Second), Udi(First)]);
        dependencies.Select(d => d.Udi.ToString()).ShouldBe([Udi(Second), Udi(First)]);
        dependencies.ShouldAllBe(d => d.Mode == ArtifactDependencyMode.Match);
    }

    [Fact]
    public async Task Export_SingleItemStringList_KeepsArrayShape()
    {
        var (artifact, dependencies) = await ExportAsync(new List<string> { First.ToString() });

        Parse(artifact).ShouldBe([Udi(First)]);
        dependencies.Count.ShouldBe(1);
    }

    [Fact]
    public async Task Export_JsonElementArray_ReturnsUdiArrayInOrderWithOneMatchDependencyEach()
    {
        using var document = JsonDocument.Parse($"[\"{First}\",\"{Second}\"]");

        var (artifact, dependencies) = await ExportAsync(document.RootElement.Clone());

        Parse(artifact).ShouldBe([Udi(First), Udi(Second)]);
        dependencies.Select(d => d.Udi.ToString()).ShouldBe([Udi(First), Udi(Second)]);
        dependencies.ShouldAllBe(d => d.Mode == ArtifactDependencyMode.Match);
    }

    [Fact]
    public async Task Export_SingleItemArray_KeepsArrayShape()
    {
        var (artifact, dependencies) = await ExportAsync($"[\"{First}\"]");

        Parse(artifact).ShouldBe([Udi(First)]);
        dependencies.Count.ShouldBe(1);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("[]")]
    [InlineData("not-a-guid")]
    [InlineData("[\"not-a-guid\"]")]
    public async Task Export_EmptyOrInvalid_ReturnsNullAndNoDependencies(string? value)
    {
        var (artifact, dependencies) = await ExportAsync(value);

        artifact.ShouldBeNull();
        dependencies.ShouldBeEmpty();
    }

    [Fact]
    public async Task Export_EmptyJsonArrayNode_ReturnsNull()
    {
        var (artifact, dependencies) = await ExportAsync(new JsonArray());

        artifact.ShouldBeNull();
        dependencies.ShouldBeEmpty();
    }

    [Fact]
    public async Task Export_ArrayWithInvalidItem_SkipsInvalidItem()
    {
        var (artifact, dependencies) = await ExportAsync($"[\"junk\",\"{First}\"]");

        Parse(artifact).ShouldBe([Udi(First)]);
        dependencies.Count.ShouldBe(1);
    }

    #endregion

    #region FromArtifactAsync

    [Fact]
    public async Task Import_SingleUdi_ReturnsGuidString()
    {
        (await ImportAsync(Udi(First))).ShouldBe(First.ToString());
    }

    [Fact]
    public async Task Import_LegacyGuid_ReturnsGuidString()
    {
        (await ImportAsync(First.ToString())).ShouldBe(First.ToString());
    }

    [Fact]
    public async Task Import_UdiArray_ReturnsGuidArrayInOrder()
    {
        var result = await ImportAsync($"[\"{Udi(Second)}\",\"{Udi(First)}\"]");

        Parse(result).ShouldBe([Second.ToString(), First.ToString()]);
    }

    [Fact]
    public async Task Import_LegacyGuidArray_ReturnsGuidArray()
    {
        var result = await ImportAsync($"[\"{First}\",\"{Second}\"]");

        Parse(result).ShouldBe([First.ToString(), Second.ToString()]);
    }

    [Fact]
    public async Task Import_SingleItemArray_KeepsArrayShape()
    {
        var result = await ImportAsync($"[\"{Udi(First)}\"]");

        Parse(result).ShouldBe([First.ToString()]);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("[]")]
    [InlineData("not-a-guid")]
    [InlineData("[\"not-a-guid\"]")]
    public async Task Import_EmptyOrInvalid_ReturnsNull(string? value)
    {
        (await ImportAsync(value)).ShouldBeNull();
    }

    [Fact]
    public async Task Import_ArrayWithInvalidItem_SkipsInvalidItem()
    {
        var result = await ImportAsync($"[\"junk\",\"{Udi(First)}\"]");

        Parse(result).ShouldBe([First.ToString()]);
    }

    #endregion

    #region Round trip

    [Fact]
    public async Task RoundTrip_TwoContexts_KeepsBothInOrderWithOneMatchDependencyEach()
    {
        var stored = $"[\"{Second}\",\"{First}\"]";

        var (artifact, dependencies) = await ExportAsync(stored);
        var imported = await ImportAsync(artifact);

        Parse(imported).ShouldBe([Second.ToString(), First.ToString()]);
        dependencies.Count.ShouldBe(2);
        dependencies.ShouldAllBe(d => d.Mode == ArtifactDependencyMode.Match);
    }

    #endregion
}
