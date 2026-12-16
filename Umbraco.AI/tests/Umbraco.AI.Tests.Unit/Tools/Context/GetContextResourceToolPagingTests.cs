// MT6 — The agent reads a resource in pages (AC1-AC8)
//
// AC5 runs the context through the processor first, as a request does, so the tool finds the cut Always resource.
using Microsoft.Extensions.Options;

using Umbraco.AI.Core.Contexts;
using Umbraco.AI.Core.Contexts.ResourceTypes;
using Umbraco.AI.Core.Tools;
using Umbraco.AI.Core.Tools.Context;

namespace Umbraco.AI.Tests.Unit.Tools.Context;

public class GetContextResourceToolPagingTests
{
    /// <summary>Numbered 99-character lines joined by line breaks: each line's start is easy to recognise.</summary>
    private static string Numbered(int totalCharacters)
        => string.Join('\n', Enumerable.Range(0, (totalCharacters / 100) + 1).Select(i => $"line {i:D6}".PadRight(99, '.')))[..totalCharacters];

    private sealed class Fixture
    {
        public Guid ResourceId { get; } = Guid.NewGuid();

        public AIContextOptions Options { get; } = new();

        public AIContextProcessor Processor { get; }

        public AIResolvedContext Context { get; }

        public IAITool Tool { get; }

        public Fixture(int characters, AIContextResourceInjectionMode mode)
        {
            var type = new Mock<IAIContextResourceType>();
            type.SetupGet(t => t.Id).Returns("text");
            type.Setup(t => t.ResolveDataAsync(It.IsAny<object?>(), It.IsAny<CancellationToken>())).ReturnsAsync((object?)null);
            type.Setup(t => t.FormatDataForLlm(It.IsAny<object?>())).Returns(Numbered(characters));
            Processor = new AIContextProcessor(new AIContextResourceTypeCollection(() => [type.Object]), Microsoft.Extensions.Options.Options.Create(Options));

            var resource = new AIResolvedResource
            {
                Id = ResourceId,
                ResourceTypeId = "text",
                Name = "Playbook",
                InjectionMode = mode,
                Source = "Test",
                ContextName = "Brand",
            };
            Context = mode == AIContextResourceInjectionMode.OnDemand
                ? new AIResolvedContext { OnDemandResources = [resource] }
                : new AIResolvedContext { InjectedResources = [resource] };

            var accessor = new AIContextAccessor();
            accessor.SetContext(Context);
            Tool = new GetContextResourceTool(accessor, Processor, Microsoft.Extensions.Options.Options.Create(Options));
        }

        public async Task<GetContextResourceResult> CallAsync(int? offset = null, int? maxCharacters = null)
            => (GetContextResourceResult)await Tool.ExecuteAsync(
                new GetContextResourceArgs(ResourceId, Offset: offset, MaxCharacters: maxCharacters), CancellationToken.None);
    }

    public class GivenAnOnDemandResourceOf50000Characters
    {
        private readonly Fixture _fixture = new(50_000, AIContextResourceInjectionMode.OnDemand);

        [Fact]
        public async Task CalledWithOnlyItsId_ItReturnsTheTextUpToTheLastLineBreakBeforeTheLimit()
            => (await _fixture.CallAsync()).Resource!.Content.Length.ShouldBeInRange(19_000, 20_000);

        [Fact]
        public async Task CalledWithOnlyItsId_TheFirstPageEndsOnAWholeLine()
            => (await _fixture.CallAsync()).Resource!.Content.ShouldEndWith(".");

        [Fact]
        public async Task TheResultCarriesTheTotalCharacters()
            => (await _fixture.CallAsync()).Resource!.TotalCharacters.ShouldBe(50_000);

        [Fact]
        public async Task TheResultCarriesOffsetZero()
            => (await _fixture.CallAsync()).Resource!.Offset.ShouldBe(0);

        [Fact]
        public async Task TheResultCarriesTheNextOffsetWhereThePageEnded()
        {
            var resource = (await _fixture.CallAsync()).Resource!;

            resource.NextOffset.ShouldBe(resource.Content.Length);
        }

        [Fact]
        public async Task CalledWithAnEarlierNextOffset_ItReturnsTheTextFromThatPoint()
        {
            var first = (await _fixture.CallAsync()).Resource!;

            var second = (await _fixture.CallAsync(offset: first.NextOffset)).Resource!;

            second.Content.TrimStart().ShouldStartWith($"line {(first.NextOffset!.Value + 1) / 100:D6}");
        }

        [Fact]
        public async Task CalledWithAnOffsetWhoseWindowReachesTheEnd_NextOffsetIsNull()
            => (await _fixture.CallAsync(offset: 40_000, maxCharacters: 20_000)).Resource!.NextOffset.ShouldBeNull();
    }

    public class GivenAnAlwaysResourceCutByTheProcessor
    {
        [Fact]
        public async Task CalledWithItsIdAndAnOffset_ItReturnsThatPartOfTheResource()
        {
            var fixture = new Fixture(112_000, AIContextResourceInjectionMode.Always);
            await fixture.Processor.ProcessContextForLlmAsync(fixture.Context);

            var result = await fixture.CallAsync(offset: 20_000);

            result.Resource!.Content.TrimStart().ShouldStartWith("line 000200");
        }
    }

    public class GivenAnOnDemandResourceOf3000Characters
    {
        [Fact]
        public async Task CalledWithOnlyItsId_ItReturnsTheWholeResource()
            => (await new Fixture(3_000, AIContextResourceInjectionMode.OnDemand).CallAsync()).Resource!.Content.ShouldBe(Numbered(3_000));
    }

    public class GivenAnAlwaysResourceThatWasNotCut
    {
        [Fact]
        public async Task CalledWithItsId_ItIsNotFound()
        {
            var fixture = new Fixture(3_000, AIContextResourceInjectionMode.Always);
            await fixture.Processor.ProcessContextForLlmAsync(fixture.Context);

            (await fixture.CallAsync()).Success.ShouldBeFalse();
        }
    }

    public class GivenTheModelCallsTheToolWithJsonArguments
    {
        [Fact]
        public async Task OffsetAndMaxCharactersAreRead()
        {
            var fixture = new Fixture(50_000, AIContextResourceInjectionMode.OnDemand);
            var json = System.Text.Json.JsonSerializer.SerializeToElement(
                new { resourceId = fixture.ResourceId, offset = 100, maxCharacters = 1_000 });

            var result = (GetContextResourceResult)await fixture.Tool.ExecuteAsync(json, CancellationToken.None);

            result.Resource!.Offset.ShouldBe(100);
            result.Resource.Content.Length.ShouldBeLessThanOrEqualTo(1_000);
        }

        [Fact]
        public async Task JustTheResourceIdStillWorks()
        {
            var fixture = new Fixture(50_000, AIContextResourceInjectionMode.OnDemand);
            var json = System.Text.Json.JsonSerializer.SerializeToElement(new { resourceId = fixture.ResourceId });

            var result = (GetContextResourceResult)await fixture.Tool.ExecuteAsync(json, CancellationToken.None);

            result.Resource!.Offset.ShouldBe(0);
        }
    }

    public class GivenANegativeOffsetOrMaxCharacters
    {
        [Fact]
        public async Task TheOffsetIsTreatedAsZero()
            => (await new Fixture(50_000, AIContextResourceInjectionMode.OnDemand).CallAsync(offset: -5)).Resource!.Offset.ShouldBe(0);

        [Fact]
        public async Task TheDefaultPageSizeIsUsed()
            => (await new Fixture(50_000, AIContextResourceInjectionMode.OnDemand).CallAsync(maxCharacters: 0)).Resource!.Content.Length.ShouldBeInRange(19_000, 20_000);
    }

    public class GivenTheOldArgsConstructor
    {
        [Fact]
        public void ItLeavesOffsetAndMaxCharactersUnset()
        {
            var args = new GetContextResourceArgs(Guid.NewGuid());

            (args.Offset, args.MaxCharacters).ShouldBe((null, null));
        }

        [Fact]
        public void ItStillDeconstructsToTheResourceId()
        {
            var id = Guid.NewGuid();
#pragma warning disable CS0618 // Deconstruct is obsolete on purpose; this spec checks it still works
            new GetContextResourceArgs(id).Deconstruct(out var resourceId);
#pragma warning restore CS0618

            resourceId.ShouldBe(id);
        }
    }

    // Sad path

    public class GivenAResourceOf50000CharactersAndAnOffsetPastTheEnd
    {
        private readonly Task<GetContextResourceResult> _result = new Fixture(50_000, AIContextResourceInjectionMode.OnDemand).CallAsync(offset: 60_000);

        [Fact]
        public async Task ItReturnsSuccessFalse()
            => (await _result).Success.ShouldBeFalse();

        [Fact]
        public async Task TheErrorGivesTheResourcesLength()
            => (await _result).Error.ShouldNotBeNull().ShouldContain("50000");
    }

    public class GivenFetchPageMaxCharactersIs50000AndTheCallAsksForMore
    {
        [Fact]
        public async Task ItReturnsAtMost50000Characters()
        {
            var fixture = new Fixture(150_000, AIContextResourceInjectionMode.OnDemand);
            fixture.Options.FetchPageMaxCharacters = 50_000;

            var result = await fixture.CallAsync(maxCharacters: 200_000);

            result.Resource!.Content.Length.ShouldBeLessThanOrEqualTo(50_000);
        }
    }
}
