// MT11 AC1/AC2: the type listing carries each type's default injection mode.
using Moq;

using Shouldly;

using Umbraco.AI.Core.Contexts;
using Umbraco.AI.Core.Contexts.ResourceTypes;
using Umbraco.AI.Core.EditableModels;
using Umbraco.AI.Web.Api.Management.ContextResourceTypes.Mapping;
using Umbraco.AI.Web.Api.Management.ContextResourceTypes.Models;
using Umbraco.Cms.Core.Mapping;

using Xunit;

namespace Umbraco.AI.Tests.Unit.Api.Management.ContextResourceTypes;

public class ContextResourceTypeMapDefinitionTests
{
    private static ContextResourceTypeResponseModel Map(IAIContextResourceType source)
    {
        var mapper = new UmbracoMapper(
            new MapDefinitionCollection(() => [new ContextResourceTypeMapDefinition()]),
            new Mock<Umbraco.Cms.Core.Scoping.ICoreScopeProvider>().Object,
            new Mock<Microsoft.Extensions.Logging.ILogger<UmbracoMapper>>().Object);
        return mapper.Map<ContextResourceTypeResponseModel>(source)!;
    }

    [Fact]
    public void ATypeThatStartsOnDemand_MapsOnDemand()
        => Map(new StubResourceType(AIContextResourceInjectionMode.OnDemand)).DefaultInjectionMode.ShouldBe("OnDemand");

    [Fact]
    public void ATypeThatStartsAlways_MapsAlways()
        => Map(new StubResourceType(AIContextResourceInjectionMode.Always)).DefaultInjectionMode.ShouldBe("Always");

    // Hand written, not a Moq mock: the built-in types' own defaults (Media OnDemand, Text Always) are
    // covered by ResourceTypeDefaultInjectionModeTests; this proves the API carries whatever a type declares.
    private sealed class StubResourceType(AIContextResourceInjectionMode mode) : IAIContextResourceType
    {
        public string Id => "stub";
        public string Name => "Stub";
        public string? Description => null;
        public string? Icon => null;
        public AIContextResourceInjectionMode DefaultInjectionMode => mode;
        public Type? SettingsType => null;
        public Type? DataType => null;
        public AIEditableModelSchema? GetSettingsSchema() => null;
        public Task<object?> ResolveDataAsync(object? settings, CancellationToken cancellationToken = default) => Task.FromResult<object?>(null);
        public string FormatDataForLlm(object? data) => string.Empty;
    }
}
