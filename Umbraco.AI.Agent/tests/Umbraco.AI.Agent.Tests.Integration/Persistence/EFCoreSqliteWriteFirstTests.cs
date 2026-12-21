using Microsoft.EntityFrameworkCore;

using Shouldly;

using Umbraco.AI.Agent.Core.Agents;
using Umbraco.AI.Agent.Core.Memory;
using Umbraco.AI.Agent.Persistence;
using Umbraco.AI.Agent.Persistence.Agents;
using Umbraco.AI.Agent.Persistence.Memory;
using Umbraco.AI.Agent.Tests.Integration.Fixtures;

using Xunit;

namespace Umbraco.AI.Agent.Tests.Integration.Persistence;

/// <summary>
/// On SQLite the CMS opens transactions deferred. A write scope that reads first takes a WAL snapshot, so
/// when another connection commits before the scope writes, the write fails with SQLITE_BUSY_SNAPSHOT (517).
/// These tests commit from a second connection right after the scope's first command and expect the write
/// to still succeed.
/// </summary>
public class EFCoreSqliteWriteFirstTests : IDisposable
{
    private readonly SqliteWalAgentDatabase _database = new();

    public void Dispose() => _database.Dispose();

    [Fact]
    public async Task Agent_SaveAsync_ExistingAgent_SucceedsWhenAnotherConnectionCommitsFirst()
    {
        // Arrange
        var id = Guid.NewGuid();
        await using (UmbracoAIAgentDbContext seed = _database.CreateContext())
        {
            seed.Agents.Add(AIAgentEntityFactory.BuildEntity(NewAgent(id, "Original")));
            await seed.SaveChangesAsync();
        }

        var repository = new EFCoreAIAgentRepository(_database.CreateScopeProvider());
        _database.ArmInterference();

        // Act
        await repository.SaveAsync(NewAgent(id, "Updated"));

        // Assert
        (await _database.WaitForInterferenceAsync()).ShouldBeTrue();
        await using UmbracoAIAgentDbContext verify = _database.CreateContext();
        (await verify.Agents.AsNoTracking().SingleAsync(a => a.Id == id)).Name.ShouldBe("Updated");
    }

    [Fact]
    public async Task Agent_DeleteAsync_SucceedsWhenAnotherConnectionCommitsFirst()
    {
        // Arrange
        var id = Guid.NewGuid();
        await using (UmbracoAIAgentDbContext seed = _database.CreateContext())
        {
            seed.Agents.Add(AIAgentEntityFactory.BuildEntity(NewAgent(id, "Doomed")));
            await seed.SaveChangesAsync();
        }

        var repository = new EFCoreAIAgentRepository(_database.CreateScopeProvider());
        _database.ArmInterference();

        // Act
        bool deleted = await repository.DeleteAsync(id);

        // Assert
        deleted.ShouldBeTrue();
        (await _database.WaitForInterferenceAsync()).ShouldBeTrue();
        await using UmbracoAIAgentDbContext verify = _database.CreateContext();
        (await verify.Agents.AnyAsync(a => a.Id == id)).ShouldBeFalse();
    }

    [Fact]
    public async Task Memory_UpdateAsync_SucceedsWhenAnotherConnectionCommitsFirst()
    {
        // Arrange
        AIMemory memory = NewMemory();
        await using (UmbracoAIAgentDbContext seed = _database.CreateContext())
        {
            seed.Memories.Add(AIMemoryEntityFactory.BuildEntity(memory));
            await seed.SaveChangesAsync();
        }

        var repository = new EFCoreAIMemoryRepository(_database.CreateScopeProvider());
        memory.Text = "Edited";
        _database.ArmInterference();

        // Act
        await repository.UpdateAsync(memory);

        // Assert
        (await _database.WaitForInterferenceAsync()).ShouldBeTrue();
        await using UmbracoAIAgentDbContext verify = _database.CreateContext();
        (await verify.Memories.AsNoTracking().SingleAsync(m => m.Id == memory.Id)).Text.ShouldBe("Edited");
    }

    private static AIAgent NewAgent(Guid id, string name) => new()
    {
        Id = id,
        Alias = $"agent-{id:N}",
        Name = name,
        AgentType = AIAgentType.Standard,
    };

    private static AIMemory NewMemory() => new()
    {
        Id = Guid.NewGuid(),
        SpaceType = AIMemorySpaceTypes.User,
        SpaceKey = Guid.NewGuid(),
        Text = "Original",
        Status = AIMemoryStatus.Active,
        CreatedByUserKey = Guid.NewGuid(),
        DateCreated = DateTime.UtcNow,
        DateModified = DateTime.UtcNow,
        LastConfirmedAt = DateTime.UtcNow,
    };
}
