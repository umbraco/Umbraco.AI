// MT2 — Stored text stays in step with the file (AC1, AC2 at the repository; AC5 removal)
//
// Runs against the in-memory SQLite fixture, like EFCoreAIContextRepositoryTests.
using Microsoft.EntityFrameworkCore;

using Umbraco.AI.Core.Media;
using Umbraco.AI.Persistence;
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

        [Fact]
        public async Task ItIsReadBackByMediaKeyWithItsText()
            => (await CreateRepository().GetByMediaKeyAsync(_key))!.Text.ShouldBe("Stored text");

        [Fact]
        public async Task ItIsReadBackWithItsPageCount()
            => (await CreateRepository().GetByMediaKeyAsync(_key))!.PageCount.ShouldBe(3);

        [Fact]
        public async Task StoringTheSameMediaKeyAgainReplacesTheText()
        {
            await CreateRepository().UpsertAsync(Row(_key, "New text", path: "/media/b/playbook.pdf"));

            (await CreateRepository().GetByMediaKeyAsync(_key))!.Text.ShouldBe("New text");
        }

        [Fact]
        public async Task StoringTheSameMediaKeyAgainKeepsOneRow()
        {
            await CreateRepository().UpsertAsync(Row(_key, "New text"));

            using var context = _fixture.CreateContext();
            context.Set<AIMediaTextEntity>().Count(e => e.MediaKey == _key).ShouldBe(1);
        }

        [Fact]
        public async Task DeletingByMediaKeyRemovesIt()
        {
            await CreateRepository().DeleteByMediaKeysAsync([_key]);

            (await CreateRepository().GetByMediaKeyAsync(_key)).ShouldBeNull();
        }
    }

    // Sad path

    // A context that lets another writer insert the same row just before its own first save,
    // like two first reads of one media item racing.
    private sealed class RacingContext : UmbracoAIDbContext
    {
        private readonly Func<AIMediaTextEntity> _rival;
        private bool _raced;

        public RacingContext(DbContextOptions<UmbracoAIDbContext> options, Func<AIMediaTextEntity> rival) : base(options)
            => _rival = rival;

        public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            if (!_raced)
            {
                _raced = true;
                var options = new DbContextOptionsBuilder<UmbracoAIDbContext>()
                    .UseSqlite(Database.GetDbConnection())
                    .Options;
                using var other = new UmbracoAIDbContext(options);
                other.Set<AIMediaTextEntity>().Add(_rival());
                await other.SaveChangesAsync(cancellationToken);
            }

            return await base.SaveChangesAsync(cancellationToken);
        }
    }

    public class GivenAnotherWriterStoredTheRowFirst : EFCoreAIMediaTextRepositoryTests
    {
        private readonly Guid _key = Guid.NewGuid();

        public GivenAnotherWriterStoredTheRowFirst(EFCoreTestFixture fixture) : base(fixture)
        {
            var options = new DbContextOptionsBuilder<UmbracoAIDbContext>()
                .UseSqlite(fixture.CreateContext().Database.GetDbConnection())
                .Options;
            var repository = new EFCoreAIMediaTextRepository(new TestEFCoreScopeProvider(
                () => new RacingContext(options, () => new AIMediaTextEntity
                {
                    MediaKey = _key,
                    SourcePath = "/media/rival.pdf",
                    MediaType = "application/pdf",
                    Text = "Rival text",
                    CharacterCount = 10,
                })));

            repository.UpsertAsync(Row(_key, "Late text")).GetAwaiter().GetResult();
        }

        [Fact]
        public async Task TheLaterWriteWinsAndTheSaveSucceeds()
            => (await CreateRepository().GetByMediaKeyAsync(_key))!.Text.ShouldBe("Late text");

        [Fact]
        public void OnlyOneRowIsKept()
        {
            using var context = _fixture.CreateContext();
            context.Set<AIMediaTextEntity>().Count(e => e.MediaKey == _key).ShouldBe(1);
        }
    }

    public class GivenNoRowWasStored : EFCoreAIMediaTextRepositoryTests
    {
        public GivenNoRowWasStored(EFCoreTestFixture fixture) : base(fixture) { }

        [Fact]
        public async Task GettingAnUnknownMediaKeyReturnsNull()
            => (await CreateRepository().GetByMediaKeyAsync(Guid.NewGuid())).ShouldBeNull();
    }
}
