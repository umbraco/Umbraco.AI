#pragma warning disable UMBRACOAI_DECISION // Exercises the experimental decision capability
#pragma warning disable MEAI001 // M.E.AI's decision types are experimental

using System.Text.Json;
using Microsoft.Extensions.AI;
using Umbraco.AI.Core.Decision;
using Umbraco.AI.Core.Models;
using Umbraco.AI.Core.Profiles;
using Umbraco.AI.Core.RuntimeContext;
using Umbraco.AI.Core.Settings;
using Umbraco.AI.Tests.Common.Builders;
using Umbraco.AI.Tests.Common.Fakes;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Notifications;

namespace Umbraco.AI.Tests.Unit.Services;

/// <summary>
/// DC-3 (AC3) — real entry point. <see cref="IAIDecisionService.GetDecisionAsync"/> and
/// <see cref="IAIDecisionService.CreateDecisionClientAsync"/> resolved exactly as a caller would use
/// them (builder in, response out), not the capability/client directly.
/// </summary>
/// <remarks>
/// See <see cref="AIDecisionServiceRealPipelineTests"/> for the notification/scope wiring against a real
/// factory. This only pins the two collaborators the service resolves (<see cref="IAIProfileService"/>
/// for profile lookup, <see cref="IAIDecisionClientFactory"/> for building the client) plus the
/// runtime-context/event plumbing.
/// </remarks>
public class AIDecisionServiceTests
{
    private readonly Mock<IAIProfileService> _profileServiceMock = new();
    private readonly Mock<IAIDecisionClientFactory> _clientFactoryMock = new();
    private readonly Mock<IEventAggregator> _eventAggregatorMock = new();
    private readonly Mock<IAIRuntimeContextAccessor> _contextAccessorMock = new();
    private readonly Mock<IAIRuntimeContextScopeProvider> _scopeProviderMock = new();
    private readonly Mock<IAIExperimentalFeatures> _experimentalFeaturesMock = new();

    public AIDecisionServiceTests()
    {
        _experimentalFeaturesMock.Setup(x => x.IsCapabilityEnabled(AICapability.Decision)).Returns(true);
    }

    private AIDecisionService CreateService()
    {
        _eventAggregatorMock
            .Setup(x => x.PublishAsync(It.IsAny<INotification>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var runtimeContext = new AIRuntimeContext([]);
        _contextAccessorMock.Setup(x => x.Context).Returns((AIRuntimeContext?)null);

        var mockScope = new Mock<IAIRuntimeContextScope>();
        mockScope.Setup(s => s.Context).Returns(runtimeContext);
        _scopeProviderMock
            .Setup(x => x.CreateScope(It.IsAny<IEnumerable<AIRequestContextItem>>()))
            .Returns(() =>
            {
                _contextAccessorMock.Setup(x => x.Context).Returns(runtimeContext);
                return mockScope.Object;
            });

        var contributors = new AIRuntimeContextContributorCollection(() => []);

        return new AIDecisionService(
            _profileServiceMock.Object,
            _clientFactoryMock.Object,
            _eventAggregatorMock.Object,
            _contextAccessorMock.Object,
            _scopeProviderMock.Object,
            contributors,
            _experimentalFeaturesMock.Object);
    }

    private static DecisionRequest Request() => new([new BinaryDecisionQuestion("q", "is this spam?", "Spam", "Not spam")])
    {
        State = JsonSerializer.SerializeToElement("text"),
    };

    private static FakeDecisionClient Answering() => new(request => new DecisionResponse(
        [new BinaryDecisionAnswer(request.Questions[0].Id, 0.95)]));

    private static AIProfile DecisionProfile(string alias)
        => new AIProfileBuilder().WithAlias(alias).WithCapability(AICapability.Decision).Build();

    private void FactoryReturns(AIProfile profile, IDecisionClient client)
        => _clientFactoryMock
            .Setup(x => x.CreateClientAsync(profile, It.IsAny<CancellationToken>()))
            .ReturnsAsync(client);

    [Fact]
    public async Task GetDecisionAsync_FlagOff_RefusesBeforeProfileLookup()
    {
        _experimentalFeaturesMock.Setup(x => x.IsCapabilityEnabled(AICapability.Decision)).Returns(false);
        var service = CreateService();

        var ex = await Should.ThrowAsync<InvalidOperationException>(
            () => service.GetDecisionAsync(b => b.WithAlias("spam").WithProfile("spam-check"), Request()));

        ex.Message.ShouldContain("Umbraco:AI:Experimental:Decision");
        _profileServiceMock.VerifyNoOtherCalls();
        _clientFactoryMock.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task CreateDecisionClientAsync_FlagOff_RefusesBeforeProfileLookup()
    {
        _experimentalFeaturesMock.Setup(x => x.IsCapabilityEnabled(AICapability.Decision)).Returns(false);
        var service = CreateService();

        await Should.ThrowAsync<InvalidOperationException>(
            () => service.CreateDecisionClientAsync(b => b.WithAlias("spam").WithProfile("spam-check")));

        _profileServiceMock.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task GetDecisionAsync_WithKnownAlias_ResolvesProfileAndReturnsResponse()
    {
        var profile = DecisionProfile("spam-check");
        _profileServiceMock
            .Setup(x => x.GetProfileByAliasAsync("spam-check", It.IsAny<CancellationToken>()))
            .ReturnsAsync(profile);
        _profileServiceMock
            .Setup(x => x.GetProfileAsync(profile.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(profile);
        FactoryReturns(profile, Answering());

        var response = await CreateService().GetDecisionAsync(b => b.WithAlias("spam").WithProfile("spam-check"), Request());

        response.Answers.Single().ShouldBeOfType<BinaryDecisionAnswer>().TrueProbability.ShouldBe(0.95);
    }

    [Fact]
    public async Task GetDecisionAsync_WithProfileId_ResolvesProfileAndReturnsResponse()
    {
        var profile = DecisionProfile("spam-check");
        _profileServiceMock
            .Setup(x => x.GetProfileAsync(profile.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(profile);
        FactoryReturns(profile, Answering());

        var response = await CreateService().GetDecisionAsync(b => b.WithAlias("spam").WithProfile(profile.Id), Request());

        response.Answers.Single().QuestionId.ShouldBe("q");
    }

    [Fact]
    public async Task GetDecisionAsync_WithUnknownAlias_ThrowsInvalidOperationException()
    {
        _profileServiceMock
            .Setup(x => x.GetProfileByAliasAsync("missing", It.IsAny<CancellationToken>()))
            .ReturnsAsync((AIProfile?)null);

        await Should.ThrowAsync<InvalidOperationException>(
            () => CreateService().GetDecisionAsync(b => b.WithAlias("spam").WithProfile("missing"), Request()));

        _profileServiceMock.Verify(
            x => x.GetDefaultProfileAsync(It.IsAny<AICapability>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task GetDecisionAsync_WithNoProfile_UsesDefaultProfile()
    {
        var profile = DecisionProfile("default-decision");
        _profileServiceMock
            .Setup(x => x.GetDefaultProfileAsync(AICapability.Decision, It.IsAny<CancellationToken>()))
            .ReturnsAsync(profile);
        FactoryReturns(profile, Answering());

        var response = await CreateService().GetDecisionAsync(b => b.WithAlias("spam"), Request());

        response.Answers.Single().QuestionId.ShouldBe("q");
    }

    [Fact]
    public async Task CreateDecisionClientAsync_WithBuilderOptions_AppliesThemToACallThatPassesNone()
    {
        var profile = DecisionProfile("default-decision");
        _profileServiceMock
            .Setup(x => x.GetDefaultProfileAsync(AICapability.Decision, It.IsAny<CancellationToken>()))
            .ReturnsAsync(profile);
        var fake = Answering();
        FactoryReturns(profile, fake);

        var client = await CreateService().CreateDecisionClientAsync(
            b => b.WithAlias("spam").WithDecisionOptions(new DecisionOptions { ModelId = "jev-mini" }));
        await client.GetDecisionAsync(Request());

        fake.ReceivedRequests.Single().Options!.ModelId.ShouldBe("jev-mini");
    }
}
