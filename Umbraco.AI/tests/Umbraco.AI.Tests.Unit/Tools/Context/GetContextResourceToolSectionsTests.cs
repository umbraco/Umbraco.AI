// MT15 — The first read of a long resource lists its sections (AC1, AC2, AC5, AC6)
//
// The text is Markdown built from headings and filler, so each heading's offset is easy to find.
using Microsoft.Extensions.Options;

using Umbraco.AI.Core.Contexts;
using Umbraco.AI.Core.Contexts.ResourceTypes;
using Umbraco.AI.Core.Tools;
using Umbraco.AI.Core.Tools.Context;

namespace Umbraco.AI.Tests.Unit.Tools.Context;

public class GetContextResourceToolSectionsTests
{
    private static readonly string Filler = new('x', 200);

    /// <summary>One heading line followed by a filler line.</summary>
    private static string Block(int level, string title, string newline = "\n")
        => $"{new string('#', level)} {title}{newline}{Filler}{newline}";

    private static string Blocks(int count, int level = 2, string newline = "\n")
        => string.Concat(Enumerable.Range(0, count).Select(i => Block(level, $"Section {i:D3}", newline)));

    private sealed class Fixture
    {
        public Guid ResourceId { get; } = Guid.NewGuid();

        public AIContextOptions Options { get; } = new();

        public IAITool Tool { get; }

        public Fixture(string text, int? maxSectionEntries = null)
        {
            if (maxSectionEntries is not null)
            {
                Options.MaxSectionEntries = maxSectionEntries.Value;
            }

            var type = new Mock<IAIContextResourceType>();
            type.SetupGet(t => t.Id).Returns("text");
            type.Setup(t => t.ResolveDataAsync(It.IsAny<object?>(), It.IsAny<CancellationToken>())).ReturnsAsync((object?)null);
            type.Setup(t => t.FormatDataForLlm(It.IsAny<object?>())).Returns(text);
            var processor = new AIContextProcessor(new AIContextResourceTypeCollection(() => [type.Object]), Microsoft.Extensions.Options.Options.Create(Options));

            var resource = new AIResolvedResource
            {
                Id = ResourceId,
                ResourceTypeId = "text",
                Name = "Playbook",
                InjectionMode = AIContextResourceInjectionMode.OnDemand,
                Source = "Test",
                ContextName = "Brand",
            };
            var accessor = new AIContextAccessor();
            accessor.SetContext(new AIResolvedContext { OnDemandResources = [resource] });
            Tool = new GetContextResourceTool(accessor, processor, Microsoft.Extensions.Options.Options.Create(Options));
        }

        public async Task<ContextResourceContent> ReadAsync(int? offset = null)
            => ((GetContextResourceResult)await Tool.ExecuteAsync(
                new GetContextResourceArgs(ResourceId, Offset: offset, MaxCharacters: null), CancellationToken.None)).Resource!;
    }

    public class GivenALongResourceWithHeadings
    {
        private readonly string _text = Block(1, "Playbook") + Blocks(120);
        private readonly Fixture _fixture;

        public GivenALongResourceWithHeadings() => _fixture = new Fixture(_text, maxSectionEntries: 200);

        [Fact]
        public async Task TheFirstReadCarriesTheSections()
            => (await _fixture.ReadAsync()).Sections.ShouldNotBeNull();

        [Fact]
        public async Task TheFirstSectionIsTheTopHeading()
            => (await _fixture.ReadAsync()).Sections![0].ShouldBe(new ContextResourceSection("Playbook", 1, 0));

        [Fact]
        public async Task EachSectionCarriesTitleLevelAndOffset()
            => (await _fixture.ReadAsync()).Sections![1].ShouldBe(new ContextResourceSection("Section 000", 2, _text.IndexOf("## Section 000", StringComparison.Ordinal)));

        [Fact]
        public async Task EveryHeadingIsListed()
            => (await _fixture.ReadAsync()).Sections!.Count.ShouldBe(121);

        [Fact]
        public async Task ReadingAtASectionsOffset_ReturnsTextStartingWithThatHeading()
        {
            var section = (await _fixture.ReadAsync()).Sections![50];

            (await _fixture.ReadAsync(section.Offset)).Content.ShouldStartWith("## Section 049");
        }

        [Fact]
        public async Task ReadingAtAnOffset_CarriesNoSections()
            => (await _fixture.ReadAsync(100)).Sections.ShouldBeNull();
    }

    public class GivenAResourceThatFitsInOnePage
    {
        [Fact]
        public async Task TheReadCarriesNoSections()
            => (await new Fixture(Blocks(5)).ReadAsync()).Sections.ShouldBeNull();
    }

    public class GivenALongResourceWithoutHeadings
    {
        [Fact]
        public async Task TheReadCarriesNoSections()
            => (await new Fixture(string.Join('\n', Enumerable.Repeat(Filler, 200))).ReadAsync()).Sections.ShouldBeNull();
    }

    public class GivenMoreHeadingsThanTheCap
    {
        private readonly string _text = Blocks(3, level: 1) + Blocks(150, level: 2);

        [Fact]
        public async Task TheSectionsStayWithinTheCap()
            => (await new Fixture(_text, maxSectionEntries: 100).ReadAsync()).Sections!.Count.ShouldBeLessThanOrEqualTo(100);

        [Fact]
        public async Task TheTopLevelsAreKept()
            => (await new Fixture(_text, maxSectionEntries: 100).ReadAsync()).Sections!.Select(s => s.Level).Distinct().ShouldBe([1]);

        [Fact]
        public async Task TheDeeperLevelsAreKeptWhenTheyFit()
            => (await new Fixture(_text, maxSectionEntries: 200).ReadAsync()).Sections!.Count.ShouldBe(153);
    }

    public class GivenMoreTopLevelHeadingsThanTheCap
    {
        private readonly Fixture _fixture = new(Blocks(150, level: 1), maxSectionEntries: 100);

        [Fact]
        public async Task TheSectionsAreCutToTheCap()
            => (await _fixture.ReadAsync()).Sections!.Count.ShouldBe(100);

        [Fact]
        public async Task TheFirstSectionsAreKept()
            => (await _fixture.ReadAsync()).Sections![99].Title.ShouldBe("Section 099");
    }

    public class GivenMoreHeadingsThanTheCapAndNoLevelOne
    {
        [Fact]
        public async Task TheSectionsAreCutToTheCap()
            => (await new Fixture(Blocks(150, level: 2), maxSectionEntries: 100).ReadAsync()).Sections!.Count.ShouldBe(100);
    }

    public class GivenCodeBlocksAndLookalikes
    {
        private readonly string _text =
            "# Real\n```\n# Not a heading\n```\n#hashtag\n" + Blocks(120);

        [Fact]
        public async Task OnlyRealHeadingsAreListed()
            => (await new Fixture(_text, maxSectionEntries: 200).ReadAsync()).Sections!.Select(s => s.Title).First().ShouldBe("Real");

        [Fact]
        public async Task AHeadingInsideAFencedBlockAndAHashtagAreSkipped()
            => (await new Fixture(_text, maxSectionEntries: 200).ReadAsync()).Sections!.Count.ShouldBe(121);
    }

    public class GivenATextWithWindowsLineBreaks
    {
        private readonly string _text = Blocks(120, newline: "\r\n");

        [Fact]
        public async Task ReadingAtASectionsOffset_ReturnsTextStartingWithThatHeading()
        {
            var fixture = new Fixture(_text, maxSectionEntries: 200);
            var section = (await fixture.ReadAsync()).Sections![30];

            (await fixture.ReadAsync(section.Offset)).Content.ShouldStartWith("## Section 030");
        }

        [Fact]
        public async Task TheTitleCarriesNoLineBreak()
            => (await new Fixture(_text).ReadAsync()).Sections![0].Title.ShouldBe("Section 000");
    }
}
