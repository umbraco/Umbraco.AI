// MT5 — A large Always resource is cut with a pointer (AC1-AC4)
//
// The resources are formatted by a mocked resource type, so only the processor's cut is under test.
using Microsoft.Extensions.Options;

using Umbraco.AI.Core.Contexts;
using Umbraco.AI.Core.Contexts.ResourceTypes;

namespace Umbraco.AI.Tests.Unit.Contexts;

public class AIContextProcessorCapTests
{
    internal static AIContextProcessor CreateProcessor(string resourceTypeId, string formatted, AIContextOptions? options = null)
    {
        var type = new Mock<IAIContextResourceType>();
        type.SetupGet(t => t.Id).Returns(resourceTypeId);
        type.Setup(t => t.ResolveDataAsync(It.IsAny<object?>(), It.IsAny<CancellationToken>())).ReturnsAsync((object?)null);
        type.Setup(t => t.FormatDataForLlm(It.IsAny<object?>())).Returns(formatted);
        return new AIContextProcessor(
            new AIContextResourceTypeCollection(() => [type.Object]),
            Options.Create(options ?? new AIContextOptions()));
    }

    internal static AIResolvedResource AlwaysResource(string resourceTypeId, Guid? id = null) => new()
    {
        Id = id ?? Guid.NewGuid(),
        ResourceTypeId = resourceTypeId,
        Name = "Playbook",
        InjectionMode = AIContextResourceInjectionMode.Always,
        Source = "Test",
        ContextName = "Brand",
    };

    /// <summary>Lines of 99 characters plus a line break, so a cut at 20,000 lands on a line break boundary.</summary>
    internal static string Lines(int totalCharacters)
        => string.Join('\n', Enumerable.Range(0, (totalCharacters / 100) + 1).Select(i => new string('a', 99))).Substring(0, totalCharacters);

    private static Task<string> BuildAsync(AIContextProcessor processor, AIResolvedResource resource)
        => processor.ProcessContextForLlmAsync(new AIResolvedContext { InjectedResources = [resource] });

    public class GivenAnAlwaysResourceUnderTheLimit
    {
        [Fact]
        public async Task TheWholeResourceIsSent()
        {
            var text = Lines(19_050);

            var result = await BuildAsync(CreateProcessor("text", text), AlwaysResource("text"));

            result.ShouldContain(text);
        }

        [Fact]
        public async Task NoPointerNoteIsAdded()
            => (await BuildAsync(CreateProcessor("text", Lines(19_050)), AlwaysResource("text"))).ShouldNotContain("[Showing the first");
    }

    public class GivenAnAlwaysResourceOverTheLimit
    {
        private readonly string _text = Lines(112_000);
        private readonly Guid _id = Guid.NewGuid();

        private Task<string> ActAsync() => BuildAsync(CreateProcessor("text", _text), AlwaysResource("text", _id));

        [Fact]
        public async Task TheTextSentEndsAtTheLastLineBreakBeforeTheLimit()
        {
            var cut = _text[.._text.LastIndexOf('\n', 19_999)];

            (await ActAsync()).ShouldContain(cut + Environment.NewLine + "[Showing the first");
        }

        [Fact]
        public async Task NoMoreThanTheLimitOfTheResourceIsSent()
            => (await ActAsync()).ShouldNotContain(_text[..20_001]);

        [Fact]
        public async Task TheCutTextIsFollowedByThePointerNoteNamingTheCountsTheIdAndTheOffset()
        {
            var offset = _text.LastIndexOf('\n', 19_999);

            (await ActAsync()).ShouldContain(
                $"[Showing the first {offset} of 112000 characters. Call get_context_resource with ID `{_id}` and offset {offset} to read on.]");
        }
    }

    public class GivenACutResource
    {
        [Fact]
        public async Task ItsIdIsRecordedOnTheContext()
        {
            var resource = AlwaysResource("text");
            var context = new AIResolvedContext { InjectedResources = [resource] };

            await CreateProcessor("text", Lines(30_000)).ProcessContextForLlmAsync(context);

            context.IsCut(resource.Id).ShouldBeTrue();
        }

        [Fact]
        public async Task AResourceUnderTheLimitIsNotRecorded()
        {
            var resource = AlwaysResource("text");
            var context = new AIResolvedContext { InjectedResources = [resource] };

            await CreateProcessor("text", Lines(19_050)).ProcessContextForLlmAsync(context);

            context.IsCut(resource.Id).ShouldBeFalse();
        }
    }

    public class GivenATextResourceOf30000CharactersSetToAlways
    {
        [Fact]
        public async Task ItIsCutTheSameWay()
            => (await BuildAsync(CreateProcessor("text", Lines(30_000)), AlwaysResource("text"))).ShouldContain("of 30000 characters. Call get_context_resource");
    }
}
