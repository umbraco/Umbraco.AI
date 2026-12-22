// MT2 — Stored text stays in step with the file (AC1, AC2 at the repository; AC5 removal)
//
// Runs against the in-memory SQLite fixture, like EFCoreAIContextRepositoryTests.
// Guessed: EFCoreAIMediaTextRepository(IEFCoreScopeProvider<UmbracoAIDbContext>) in
// Umbraco.AI.Persistence.MediaText, with the AIMediaText model from Core as its public shape.
using Umbraco.AI.Core.Media;
using Umbraco.AI.Persistence.MediaText;
using Umbraco.AI.Tests.Common.Fixtures;

namespace Umbraco.AI.Tests.Unit.Repositories;

public class EFCoreAIMediaTextRepositoryTests : IClassFixture<EFCoreTestFixture>
{
    private readonly EFCoreTestFixture _fixture;

    public EFCoreAIMediaTextRepositoryTests(EFCoreTestFixture fixture) => _fixture = fixture;

    private EFCoreAIMediaTextRepository CreateRepository()
        => new(new TestEFCoreScopeProvider(() => _fixture.CreateContext()));

    private static AIMediaText Row(Guid key, string text, string path = "/media/a/playbook.pdf") => new()
    {
        MediaKey = key,
        SourcePath = path,
        SourceBytes = 1000,
        MediaType = "application/pdf",
        Status = AIMediaTextStatus.Extracted,
        Text = text,
        CharacterCount = text.Length,
        PageCount = 3,
        ExtractorVersion = 1,
    };

    public class GivenARowWasStored : EFCoreAIMediaTextRepositoryTests
    {
        private readonly Guid _key = Guid.NewGuid();

        public GivenARowWasStored(EFCoreTestFixture fixture) : base(fixture)
        {
            CreateRepository().UpsertAsync(Row(_key, "Stored text")).GetAwaiter().GetResult();
        }

        [Fact(Skip = "Pending")]
        public async Task ItIsReadBackByMediaKeyWithItsText()
            => (await CreateRepository().GetByMediaKeyAsync(_key))!.Text.ShouldBe("Stored text");

        [Fact(Skip = "Pending")]
        public async Task ItIsReadBackWithItsPageCount()
            => (await CreateRepository().GetByMediaKeyAsync(_key))!.PageCount.ShouldBe(3);

        [Fact(Skip = "Pending")]
        public async Task StoringTheSameMediaKeyAgainReplacesTheText()
        {
            await CreateRepository().UpsertAsync(Row(_key, "New text", path: "/media/b/playbook.pdf"));

            (await CreateRepository().GetByMediaKeyAsync(_key))!.Text.ShouldBe("New text");
        }

        [Fact(Skip = "Pending")]
        public async Task StoringTheSameMediaKeyAgainKeepsOneRow()
        {
            await CreateRepository().UpsertAsync(Row(_key, "New text"));

            using var context = _fixture.CreateContext();
            context.Set<AIMediaTextEntity>().Count(e => e.MediaKey == _key).ShouldBe(1);
        }

        [Fact(Skip = "Pending")]
        public async Task DeletingByMediaKeyRemovesIt()
        {
            await CreateRepository().DeleteByMediaKeysAsync([_key]);

            (await CreateRepository().GetByMediaKeyAsync(_key)).ShouldBeNull();
        }
    }

    // Sad path

    public class GivenNoRowWasStored : EFCoreAIMediaTextRepositoryTests
    {
        public GivenNoRowWasStored(EFCoreTestFixture fixture) : base(fixture) { }

        [Fact(Skip = "Pending")]
        public async Task GettingAnUnknownMediaKeyReturnsNull()
            => (await CreateRepository().GetByMediaKeyAsync(Guid.NewGuid())).ShouldBeNull();
    }
}
