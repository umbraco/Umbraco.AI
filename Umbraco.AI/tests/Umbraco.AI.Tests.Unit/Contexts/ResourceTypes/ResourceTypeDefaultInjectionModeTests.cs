using System.Reflection;

using Moq;

using Shouldly;

using Umbraco.AI.Core.Contexts;
using Umbraco.AI.Core.Contexts.ResourceTypes;
using Umbraco.AI.Core.Contexts.ResourceTypes.BuiltIn;
using Umbraco.AI.Core.Media;
using Umbraco.Cms.Core.Security;
using Umbraco.Cms.Core.Security.Authorization;
using Umbraco.Cms.Core.Web;

using Xunit;

namespace Umbraco.AI.Tests.Unit.Contexts.ResourceTypes;

/// <summary>
/// Each resource type declares the injection mode a new resource starts with (MT11 AC1-AC2).
/// </summary>
public class ResourceTypeDefaultInjectionModeTests
{
    private static readonly IAIContextResourceTypeInfrastructure Infrastructure
        = new Mock<IAIContextResourceTypeInfrastructure>().Object;

    [Fact]
    public void Media_DefaultsToOnDemand()
    {
        var sut = new MediaResourceType(
            Infrastructure,
            new Mock<IUmbracoContextAccessor>().Object,
            new Mock<IMediaPermissionAuthorizer>().Object,
            new Mock<IBackOfficeSecurityAccessor>().Object,
            new Mock<IAIMediaTextService>().Object);

        ((IAIContextResourceType)sut).DefaultInjectionMode.ShouldBe(AIContextResourceInjectionMode.OnDemand);
    }

    [Fact]
    public void Text_DefaultsToAlways()
        => ((IAIContextResourceType)new TextResourceType(Infrastructure))
            .DefaultInjectionMode.ShouldBe(AIContextResourceInjectionMode.Always);

    [Fact]
    public void BrandVoice_DefaultsToAlways()
        => ((IAIContextResourceType)new BrandVoiceResourceType(Infrastructure))
            .DefaultInjectionMode.ShouldBe(AIContextResourceInjectionMode.Always);

    [Fact]
    public void Content_DefaultsToAlways()
        => typeof(ContentResourceType).GetCustomAttribute<AIContextResourceTypeAttribute>()!
            .DefaultInjectionMode.ShouldBe(AIContextResourceInjectionMode.Always);

    [Fact]
    public void Attribute_DefaultsToAlways()
        => new AIContextResourceTypeAttribute("x", "X")
            .DefaultInjectionMode.ShouldBe(AIContextResourceInjectionMode.Always);

    [Fact]
    public void TypeThatDoesNotDeclareOne_FallsBackToAlways()
        => new Mock<IAIContextResourceType>().Object.DefaultInjectionMode.ShouldBe(AIContextResourceInjectionMode.Always);
}
