using Microsoft.EntityFrameworkCore;

using Shouldly;

using Umbraco.AI.Search.Db;
using Umbraco.AI.Search.Db.VectorStore;
using Umbraco.AI.Search.Tests.Unit.Fixtures;

using Xunit;

namespace Umbraco.AI.Search.Tests.Unit.VectorStore;

/// <summary>
/// Runs the EF Core vector store against a real WAL SQLite file. The write-first tests have another
/// connection commit right after each scope's first command: a scope that read first fails with
/// SQLite Error 5 (busy snapshot), one that wrote first succeeds.
/// </summary>
public sealed class EFCoreAIVectorStoreSqliteTests : IDisposable
{
    private const string IndexName = "index-a";
    private const string OtherIndexName = "index-b";

    private readonly SqliteWalSearchDatabase _database = new();
    private readonly EFCoreAIVectorStore _store;

    public EFCoreAIVectorStoreSqliteTests()
    {
        _store = new EFCoreAIVectorStore(_database.CreateScopeProvider());
    }

    public void Dispose() => _database.Dispose();

    // ── Write first under a concurrent commit ──────────────────────────

    [Fact]
    public async Task UpsertAsync_NewRow_SucceedsWhenAnotherConnectionCommitsMidScope()
    {
        _database.ArmInterference();

        await _store.UpsertAsync(IndexName, "doc1", "en-US", 0, new float[] { 1f, 0f });

        (await _database.WaitForInterferenceAsync()).ShouldBeTrue();
        (await CountRowsAsync()).ShouldBe(1);
    }

    [Fact]
    public async Task UpsertAsync_ExistingRow_SucceedsWhenAnotherConnectionCommitsMidScope()
    {
        await _store.UpsertAsync(IndexName, "doc1", "en-US", 0, new float[] { 1f, 0f });
        _database.ArmInterference();

        await _store.UpsertAsync(IndexName, "doc1", "en-US", 0, new float[] { 0f, 1f });

        (await _database.WaitForInterferenceAsync()).ShouldBeTrue();
        (await CountRowsAsync()).ShouldBe(1);
    }

    [Fact]
    public async Task DeleteAsync_SucceedsWhenAnotherConnectionCommitsMidScope()
    {
        await _store.UpsertAsync(IndexName, "doc1", "en-US", 0, new float[] { 1f, 0f });
        _database.ArmInterference();

        await _store.DeleteAsync(IndexName, "doc1", "en-US");

        (await _database.WaitForInterferenceAsync()).ShouldBeTrue();
        (await CountRowsAsync()).ShouldBe(0);
    }

    [Fact]
    public async Task DeleteDocumentAsync_SucceedsWhenAnotherConnectionCommitsMidScope()
    {
        await _store.UpsertAsync(IndexName, "doc1", "en-US", 0, new float[] { 1f, 0f });
        _database.ArmInterference();

        await _store.DeleteDocumentAsync(IndexName, "doc1");

        (await _database.WaitForInterferenceAsync()).ShouldBeTrue();
        (await CountRowsAsync()).ShouldBe(0);
    }

    [Fact]
    public async Task ResetAsync_SucceedsWhenAnotherConnectionCommitsMidScope()
    {
        await _store.UpsertAsync(IndexName, "doc1", "en-US", 0, new float[] { 1f, 0f });
        _database.ArmInterference();

        await _store.ResetAsync(IndexName);

        (await _database.WaitForInterferenceAsync()).ShouldBeTrue();
        (await CountRowsAsync()).ShouldBe(0);
    }

    // ── Behavior ───────────────────────────────────────────────────────

    [Fact]
    public async Task UpsertAsync_SameChunk_ReplacesVectorAndMetadata()
    {
        await _store.UpsertAsync(IndexName, "doc1", "en-US", 0, new float[] { 1f, 0f }, new Dictionary<string, object> { ["v"] = "old" });

        await _store.UpsertAsync(IndexName, "doc1", "en-US", 0, new float[] { 0f, 1f }, new Dictionary<string, object> { ["v"] = "new" });

        List<AIVectorEntryEntity> rows = await GetRowsAsync();
        rows.Count.ShouldBe(1);
        EFCoreAIVectorStore.JsonToVector(rows[0].Vector).ShouldBe(new[] { 0f, 1f });
        rows[0].Metadata.ShouldNotBeNull();
        rows[0].Metadata!.ShouldContain("new");
        rows[0].Metadata!.ShouldNotContain("old");
    }

    [Fact]
    public async Task UpsertAsync_SameChunk_KeepsTheRowId()
    {
        await _store.UpsertAsync(IndexName, "doc1", "en-US", 0, new float[] { 1f, 0f });
        long idBefore = (await GetRowsAsync()).Single().Id;

        await _store.UpsertAsync(IndexName, "doc1", "en-US", 0, new float[] { 0f, 1f });

        (await GetRowsAsync()).Single().Id.ShouldBe(idBefore);
    }

    [Fact]
    public async Task UpsertAsync_NullCulture_ReplacesTheInvariantRow()
    {
        await _store.UpsertAsync(IndexName, "doc1", null, 0, new float[] { 1f, 0f });

        await _store.UpsertAsync(IndexName, "doc1", null, 0, new float[] { 0f, 1f });

        List<AIVectorEntryEntity> rows = await GetRowsAsync();
        rows.Count.ShouldBe(1);
        rows[0].Culture.ShouldBeNull();
        EFCoreAIVectorStore.JsonToVector(rows[0].Vector).ShouldBe(new[] { 0f, 1f });
    }

    [Fact]
    public async Task UpsertAsync_LeavesOtherCulturesChunksAndIndexesAlone()
    {
        await _store.UpsertAsync(IndexName, "doc1", null, 0, new float[] { 1f, 0f });
        await _store.UpsertAsync(IndexName, "doc1", "en-US", 0, new float[] { 1f, 0f });
        await _store.UpsertAsync(IndexName, "doc1", "en-US", 1, new float[] { 1f, 0f });
        await _store.UpsertAsync(OtherIndexName, "doc1", "en-US", 0, new float[] { 1f, 0f });

        await _store.UpsertAsync(IndexName, "doc1", "en-US", 0, new float[] { 0f, 1f });

        List<AIVectorEntryEntity> rows = await GetRowsAsync();
        rows.Count.ShouldBe(4);
        rows.Count(r => r.Vector == EFCoreAIVectorStore.VectorToJson(new float[] { 0f, 1f })).ShouldBe(1);
    }

    [Fact]
    public async Task DeleteAsync_NullCulture_DeletesOnlyInvariantRows()
    {
        await SeedTwoIndexesAsync();

        await _store.DeleteAsync(IndexName, "doc1", null);

        (await GetKeysAsync()).ShouldBe(
            new[]
            {
                $"{IndexName}|doc1|da-DK|0",
                $"{IndexName}|doc1|en-US|0",
                $"{IndexName}|doc1|en-US|1",
                $"{IndexName}|doc2|en-US|0",
                $"{OtherIndexName}|doc1||0",
                $"{OtherIndexName}|doc1|en-US|0",
            },
            ignoreOrder: true);
    }

    [Fact]
    public async Task DeleteAsync_Culture_DeletesOnlyThatCulturesRows()
    {
        await SeedTwoIndexesAsync();

        await _store.DeleteAsync(IndexName, "doc1", "en-US");

        (await GetKeysAsync()).ShouldBe(
            new[]
            {
                $"{IndexName}|doc1||0",
                $"{IndexName}|doc1|da-DK|0",
                $"{IndexName}|doc2|en-US|0",
                $"{OtherIndexName}|doc1||0",
                $"{OtherIndexName}|doc1|en-US|0",
            },
            ignoreOrder: true);
    }

    [Fact]
    public async Task DeleteDocumentAsync_DeletesEveryCultureOfThatDocumentInThatIndexOnly()
    {
        await SeedTwoIndexesAsync();

        await _store.DeleteDocumentAsync(IndexName, "doc1");

        (await GetKeysAsync()).ShouldBe(
            new[]
            {
                $"{IndexName}|doc2|en-US|0",
                $"{OtherIndexName}|doc1||0",
                $"{OtherIndexName}|doc1|en-US|0",
            },
            ignoreOrder: true);
    }

    [Fact]
    public async Task ResetAsync_LeavesOtherIndexesAlone()
    {
        await SeedTwoIndexesAsync();

        await _store.ResetAsync(IndexName);

        (await GetKeysAsync()).ShouldBe(
            new[]
            {
                $"{OtherIndexName}|doc1||0",
                $"{OtherIndexName}|doc1|en-US|0",
            },
            ignoreOrder: true);
    }

    // ── Helpers ────────────────────────────────────────────────────────

    private async Task SeedTwoIndexesAsync()
    {
        float[] vector = { 1f, 0f };
        await _store.UpsertAsync(IndexName, "doc1", null, 0, vector);
        await _store.UpsertAsync(IndexName, "doc1", "en-US", 0, vector);
        await _store.UpsertAsync(IndexName, "doc1", "en-US", 1, vector);
        await _store.UpsertAsync(IndexName, "doc1", "da-DK", 0, vector);
        await _store.UpsertAsync(IndexName, "doc2", "en-US", 0, vector);
        await _store.UpsertAsync(OtherIndexName, "doc1", null, 0, vector);
        await _store.UpsertAsync(OtherIndexName, "doc1", "en-US", 0, vector);
    }

    private async Task<int> CountRowsAsync()
    {
        using UmbracoAISearchDbContext context = _database.CreateContext();
        return await context.VectorEntries.CountAsync();
    }

    private async Task<List<AIVectorEntryEntity>> GetRowsAsync()
    {
        using UmbracoAISearchDbContext context = _database.CreateContext();
        return await context.VectorEntries.AsNoTracking().ToListAsync();
    }

    private async Task<string[]> GetKeysAsync()
        => (await GetRowsAsync())
            .Select(r => $"{r.IndexName}|{r.DocumentId}|{r.Culture}|{r.ChunkIndex}")
            .ToArray();
}
