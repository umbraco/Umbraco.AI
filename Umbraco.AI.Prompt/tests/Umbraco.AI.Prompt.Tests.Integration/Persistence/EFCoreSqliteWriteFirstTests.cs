using Microsoft.EntityFrameworkCore;

using Shouldly;

using Umbraco.AI.Prompt.Core.Prompts;
using Umbraco.AI.Prompt.Persistence;
using Umbraco.AI.Prompt.Persistence.Prompts;
using Umbraco.AI.Prompt.Tests.Integration.Fixtures;

using Xunit;

namespace Umbraco.AI.Prompt.Tests.Integration.Persistence;

/// <summary>
/// On SQLite the CMS opens transactions deferred. A write scope that reads first takes a WAL snapshot, so
/// when another connection commits before the scope writes, the write fails with SQLITE_BUSY_SNAPSHOT (517).
/// These tests commit from a second connection right after the scope's first command and expect the write
/// to still succeed.
/// </summary>
public class EFCoreSqliteWriteFirstTests : IDisposable
{
    private readonly SqliteWalPromptDatabase _database = new();

    public void Dispose() => _database.Dispose();

    [Fact]
    public async Task Prompt_SaveAsync_ExistingPrompt_SucceedsWhenAnotherConnectionCommitsFirst()
    {
        // Arrange
        var id = Guid.NewGuid();
        await using (UmbracoAIPromptDbContext seed = _database.CreateContext())
        {
            seed.Prompts.Add(AIPromptEntityFactory.BuildEntity(NewPrompt(id, "Original")));
            await seed.SaveChangesAsync();
        }

        var repository = new EFCoreAIPromptRepository(_database.CreateScopeProvider());
        _database.ArmInterference();

        // Act
        await repository.SaveAsync(NewPrompt(id, "Updated"));

        // Assert
        (await _database.WaitForInterferenceAsync()).ShouldBeTrue();
        await using UmbracoAIPromptDbContext verify = _database.CreateContext();
        (await verify.Prompts.AsNoTracking().SingleAsync(p => p.Id == id)).Name.ShouldBe("Updated");
    }

    [Fact]
    public async Task Prompt_DeleteAsync_SucceedsWhenAnotherConnectionCommitsFirst()
    {
        // Arrange
        var id = Guid.NewGuid();
        await using (UmbracoAIPromptDbContext seed = _database.CreateContext())
        {
            seed.Prompts.Add(AIPromptEntityFactory.BuildEntity(NewPrompt(id, "Doomed")));
            await seed.SaveChangesAsync();
        }

        var repository = new EFCoreAIPromptRepository(_database.CreateScopeProvider());
        _database.ArmInterference();

        // Act
        bool deleted = await repository.DeleteAsync(id);

        // Assert
        deleted.ShouldBeTrue();
        (await _database.WaitForInterferenceAsync()).ShouldBeTrue();
        await using UmbracoAIPromptDbContext verify = _database.CreateContext();
        (await verify.Prompts.AnyAsync(p => p.Id == id)).ShouldBeFalse();
    }

    private static AIPrompt NewPrompt(Guid id, string name) => new()
    {
        Id = id,
        Alias = $"prompt-{id:N}",
        Name = name,
        Instructions = "Do the thing.",
    };
}
