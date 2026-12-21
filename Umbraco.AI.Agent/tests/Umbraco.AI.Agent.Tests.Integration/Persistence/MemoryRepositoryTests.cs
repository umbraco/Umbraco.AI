using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

using Shouldly;

using Umbraco.AI.Agent.Core.Memory;
using Umbraco.AI.Agent.Persistence;
using Umbraco.AI.Agent.Persistence.Memory;
using Umbraco.AI.Agent.Tests.Integration.Fixtures;
using Umbraco.AI.Core.Configuration;

using Xunit;

namespace Umbraco.AI.Agent.Tests.Integration.Persistence;

/// <summary>
/// The memory repository against the real SQLite migrations: the table exists, rows round-trip, and every
/// delete and purge touches only the rows it should.
/// </summary>
public class MemoryRepositoryTests : IDisposable
{
    private static readonly DateTime Now = new(2026, 12, 2, 12, 0, 0, DateTimeKind.Utc);

    private readonly SqliteConnection _connection;
    private readonly EFCoreAIMemoryRepository _repository;

    public MemoryRepositoryTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        using (UmbracoAIAgentDbContext db = CreateContext())
        {
            db.Database.Migrate();
        }

        _repository = new EFCoreAIMemoryRepository(new TestEFCoreScopeProvider(CreateContext));
    }

    public void Dispose() => _connection.Dispose();

    #region Happy path

    [Fact]
    public async Task AddAsync_ThenGetById_RoundTripsEveryField()
    {
        var userKey = Guid.NewGuid();
        var agentId = Guid.NewGuid();
        var replacedBy = Guid.NewGuid();
        AIMemory memory = NewMemory(AIMemorySpaceTypes.UserAgent, userKey, agentId);
        memory.Kind = AIMemoryKind.Lesson;
        memory.Status = AIMemoryStatus.Held;
        memory.HoldReason = "echoes-content";
        memory.ReplacedById = replacedBy;
        memory.ExpiresAt = Now.AddDays(3);

        await _repository.AddAsync(memory);
        AIMemory? loaded = await _repository.GetByIdAsync(memory.Id);

        loaded.ShouldNotBeNull();
        loaded.SpaceType.ShouldBe(AIMemorySpaceTypes.UserAgent);
        loaded.SpaceKey.ShouldBe(userKey);
        loaded.AgentId.ShouldBe(agentId);
        loaded.Text.ShouldBe(memory.Text);
        loaded.Kind.ShouldBe(AIMemoryKind.Lesson);
        loaded.Status.ShouldBe(AIMemoryStatus.Held);
        loaded.HoldReason.ShouldBe("echoes-content");
        loaded.ReplacedById.ShouldBe(replacedBy);
        loaded.ExpiresAt.ShouldBe(Now.AddDays(3));
        loaded.CreatedByUserKey.ShouldBe(memory.CreatedByUserKey);
        loaded.DateCreated.ShouldBe(memory.DateCreated);
        loaded.DateModified.ShouldBe(memory.DateModified);
    }

    [Fact]
    public async Task AddAsync_WithoutId_AssignsOne()
    {
        AIMemory memory = NewMemory(AIMemorySpaceTypes.User, Guid.NewGuid());
        memory.Id = Guid.Empty;

        AIMemory saved = await _repository.AddAsync(memory);

        saved.Id.ShouldNotBe(Guid.Empty);
        (await _repository.GetByIdAsync(saved.Id)).ShouldNotBeNull();
    }

    [Fact]
    public async Task UpdateAsync_ChangesTheStoredRow()
    {
        AIMemory memory = await _repository.AddAsync(NewMemory(AIMemorySpaceTypes.User, Guid.NewGuid()));

        memory.Text = "Edited";
        memory.Status = AIMemoryStatus.Replaced;
        memory.ReplacedById = Guid.NewGuid();
        await _repository.UpdateAsync(memory);

        AIMemory? loaded = await _repository.GetByIdAsync(memory.Id);
        loaded!.Text.ShouldBe("Edited");
        loaded.Status.ShouldBe(AIMemoryStatus.Replaced);
        loaded.ReplacedById.ShouldBe(memory.ReplacedById);
    }

    [Fact]
    public async Task GetBySpaceAsync_ReturnsEveryStatusOldestFirst()
    {
        var userKey = Guid.NewGuid();
        var space = new AIMemorySpace(AIMemorySpaceTypes.User, userKey);
        AIMemory newer = NewMemory(AIMemorySpaceTypes.User, userKey, dateCreated: Now);
        AIMemory older = NewMemory(AIMemorySpaceTypes.User, userKey, dateCreated: Now.AddDays(-1));
        older.Status = AIMemoryStatus.Forgotten;
        await _repository.AddAsync(newer);
        await _repository.AddAsync(older);

        IReadOnlyList<AIMemory> listed = await _repository.GetBySpaceAsync(space);

        listed.Select(m => m.Id).ShouldBe([older.Id, newer.Id]);
    }

    [Fact]
    public async Task GetBySpaceAsync_ForAUserSpace_LeavesOutUserAgentRowsOfTheSameUser()
    {
        var userKey = Guid.NewGuid();
        var agentId = Guid.NewGuid();
        AIMemory aboutYou = await _repository.AddAsync(NewMemory(AIMemorySpaceTypes.User, userKey));
        AIMemory withAgent = await _repository.AddAsync(NewMemory(AIMemorySpaceTypes.UserAgent, userKey, agentId));

        (await _repository.GetBySpaceAsync(new AIMemorySpace(AIMemorySpaceTypes.User, userKey)))
            .Select(m => m.Id).ShouldBe([aboutYou.Id]);
        (await _repository.GetBySpaceAsync(new AIMemorySpace(AIMemorySpaceTypes.UserAgent, userKey, agentId)))
            .Select(m => m.Id).ShouldBe([withAgent.Id]);
        (await _repository.GetBySpaceAsync(new AIMemorySpace(AIMemorySpaceTypes.UserAgent, userKey, Guid.NewGuid())))
            .ShouldBeEmpty();
    }

    [Fact]
    public async Task DeleteAsync_RemovesOnlyThatRow()
    {
        var userKey = Guid.NewGuid();
        AIMemory gone = await _repository.AddAsync(NewMemory(AIMemorySpaceTypes.User, userKey));
        AIMemory kept = await _repository.AddAsync(NewMemory(AIMemorySpaceTypes.User, userKey));

        (await _repository.DeleteAsync(gone.Id)).ShouldBeTrue();

        (await _repository.GetByIdAsync(gone.Id)).ShouldBeNull();
        (await _repository.GetByIdAsync(kept.Id)).ShouldNotBeNull();
    }

    [Fact]
    public async Task DeleteStaleAsync_RemovesExpiredRows()
    {
        var space = new AIMemorySpace(AIMemorySpaceTypes.User, Guid.NewGuid());
        AIMemory expired = NewMemory(space.SpaceType, space.SpaceKey);
        expired.ExpiresAt = Now.AddMinutes(-1);
        AIMemory notYet = NewMemory(space.SpaceType, space.SpaceKey);
        notYet.ExpiresAt = Now.AddDays(1);
        AIMemory never = NewMemory(space.SpaceType, space.SpaceKey);
        foreach (AIMemory m in new[] { expired, notYet, never })
        {
            await _repository.AddAsync(m);
        }

        int deleted = await _repository.DeleteStaleAsync(space, Now, Now.AddDays(-7));

        deleted.ShouldBe(1);
        (await _repository.GetBySpaceAsync(space)).Select(m => m.Id).ShouldBe([notYet.Id, never.Id], ignoreOrder: true);
    }

    [Theory]
    [InlineData(AIMemoryStatus.Replaced)]
    [InlineData(AIMemoryStatus.Forgotten)]
    public async Task DeleteStaleAsync_RemovesReplacedAndForgottenRowsOlderThanTheCutoff(AIMemoryStatus status)
    {
        var space = new AIMemorySpace(AIMemorySpaceTypes.User, Guid.NewGuid());
        AIMemory old = NewMemory(space.SpaceType, space.SpaceKey);
        old.Status = status;
        old.DateModified = Now.AddDays(-8);
        AIMemory recent = NewMemory(space.SpaceType, space.SpaceKey);
        recent.Status = status;
        recent.DateModified = Now.AddDays(-6);
        await _repository.AddAsync(old);
        await _repository.AddAsync(recent);

        await _repository.DeleteStaleAsync(space, Now, Now.AddDays(-7));

        (await _repository.GetByIdAsync(old.Id)).ShouldBeNull();
        (await _repository.GetByIdAsync(recent.Id)).ShouldNotBeNull();
    }

    [Theory]
    [InlineData(AIMemoryStatus.Active)]
    [InlineData(AIMemoryStatus.Held)]
    public async Task DeleteStaleAsync_KeepsOldActiveAndHeldRows(AIMemoryStatus status)
    {
        var space = new AIMemorySpace(AIMemorySpaceTypes.User, Guid.NewGuid());
        AIMemory old = NewMemory(space.SpaceType, space.SpaceKey);
        old.Status = status;
        old.DateModified = Now.AddDays(-30);
        await _repository.AddAsync(old);

        (await _repository.DeleteStaleAsync(space, Now, Now.AddDays(-7))).ShouldBe(0);

        (await _repository.GetByIdAsync(old.Id)).ShouldNotBeNull();
    }

    [Fact]
    public async Task DeleteStaleAsync_TouchesOnlyTheGivenSpace()
    {
        AIMemory other = NewMemory(AIMemorySpaceTypes.User, Guid.NewGuid());
        other.ExpiresAt = Now.AddDays(-1);
        await _repository.AddAsync(other);

        await _repository.DeleteStaleAsync(new AIMemorySpace(AIMemorySpaceTypes.User, Guid.NewGuid()), Now, Now.AddDays(-7));

        (await _repository.GetByIdAsync(other.Id)).ShouldNotBeNull();
    }

    [Fact]
    public async Task DeleteBySpaceAsync_RemovesEveryStatusInThatSpaceOnly()
    {
        var userKey = Guid.NewGuid();
        var agentId = Guid.NewGuid();
        AIMemory held = NewMemory(AIMemorySpaceTypes.UserAgent, userKey, agentId);
        held.Status = AIMemoryStatus.Held;
        await _repository.AddAsync(held);
        await _repository.AddAsync(NewMemory(AIMemorySpaceTypes.UserAgent, userKey, agentId));
        AIMemory otherAgent = await _repository.AddAsync(NewMemory(AIMemorySpaceTypes.UserAgent, userKey, Guid.NewGuid()));
        AIMemory aboutYou = await _repository.AddAsync(NewMemory(AIMemorySpaceTypes.User, userKey));

        int deleted = await _repository.DeleteBySpaceAsync(new AIMemorySpace(AIMemorySpaceTypes.UserAgent, userKey, agentId));

        deleted.ShouldBe(2);
        (await _repository.GetByIdAsync(otherAgent.Id)).ShouldNotBeNull();
        (await _repository.GetByIdAsync(aboutYou.Id)).ShouldNotBeNull();
    }

    [Fact]
    public async Task DeleteBySpaceKeyAsync_RemovesAUsersLayersAndKeepsTheirSavesInOtherSpaces()
    {
        var userKey = Guid.NewGuid();
        AIMemory aboutYou = await _repository.AddAsync(NewMemory(AIMemorySpaceTypes.User, userKey));
        AIMemory withAgent = await _repository.AddAsync(NewMemory(AIMemorySpaceTypes.UserAgent, userKey, Guid.NewGuid()));
        AIMemory inProject = NewMemory("project", Guid.NewGuid());
        inProject.CreatedByUserKey = userKey;
        await _repository.AddAsync(inProject);
        AIMemory otherUser = await _repository.AddAsync(NewMemory(AIMemorySpaceTypes.User, Guid.NewGuid()));

        await _repository.DeleteBySpaceKeyAsync(AIMemorySpaceTypes.User, userKey);
        await _repository.DeleteBySpaceKeyAsync(AIMemorySpaceTypes.UserAgent, userKey);

        (await _repository.GetByIdAsync(aboutYou.Id)).ShouldBeNull();
        (await _repository.GetByIdAsync(withAgent.Id)).ShouldBeNull();
        (await _repository.GetByIdAsync(inProject.Id)).ShouldNotBeNull();
        (await _repository.GetByIdAsync(otherUser.Id)).ShouldNotBeNull();
    }

    [Fact]
    public async Task DeleteByAgentAsync_RemovesThatAgentsPrivateMemoriesForEveryUser()
    {
        var agentA = Guid.NewGuid();
        AIMemory first = await _repository.AddAsync(NewMemory(AIMemorySpaceTypes.UserAgent, Guid.NewGuid(), agentA));
        AIMemory second = await _repository.AddAsync(NewMemory(AIMemorySpaceTypes.UserAgent, Guid.NewGuid(), agentA));
        AIMemory otherAgent = await _repository.AddAsync(NewMemory(AIMemorySpaceTypes.UserAgent, Guid.NewGuid(), Guid.NewGuid()));
        AIMemory aboutYou = await _repository.AddAsync(NewMemory(AIMemorySpaceTypes.User, Guid.NewGuid()));

        int deleted = await _repository.DeleteByAgentAsync(AIMemorySpaceTypes.UserAgent, agentA);

        deleted.ShouldBe(2);
        (await _repository.GetByIdAsync(first.Id)).ShouldBeNull();
        (await _repository.GetByIdAsync(second.Id)).ShouldBeNull();
        (await _repository.GetByIdAsync(otherAgent.Id)).ShouldNotBeNull();
        (await _repository.GetByIdAsync(aboutYou.Id)).ShouldNotBeNull();
    }

    #endregion

    #region Sad path

    [Fact]
    public async Task GetByIdAsync_WhenNotStored_ReturnsNull()
    {
        (await _repository.GetByIdAsync(Guid.NewGuid())).ShouldBeNull();
    }

    [Fact]
    public async Task DeleteAsync_WhenNotStored_ReturnsFalse()
    {
        (await _repository.DeleteAsync(Guid.NewGuid())).ShouldBeFalse();
    }

    [Fact]
    public async Task UpdateAsync_WhenNotStored_Throws()
    {
        await Should.ThrowAsync<InvalidOperationException>(
            () => _repository.UpdateAsync(NewMemory(AIMemorySpaceTypes.User, Guid.NewGuid())));
    }

    [Fact]
    public async Task GetBySpaceAsync_WhenNothingIsStored_ReturnsEmpty()
    {
        (await _repository.GetBySpaceAsync(new AIMemorySpace(AIMemorySpaceTypes.User, Guid.NewGuid()))).ShouldBeEmpty();
    }

    #endregion

    private static AIMemory NewMemory(string spaceType, Guid spaceKey, Guid? agentId = null, DateTime? dateCreated = null) => new()
    {
        Id = Guid.NewGuid(),
        SpaceType = spaceType,
        SpaceKey = spaceKey,
        AgentId = agentId,
        Text = "Prefers short answers",
        Kind = AIMemoryKind.Fact,
        Status = AIMemoryStatus.Active,
        LastConfirmedAt = dateCreated ?? Now,
        CreatedByUserKey = spaceKey,
        DateCreated = dateCreated ?? Now,
        DateModified = dateCreated ?? Now,
    };

    // A fresh context per scope, because the test scope disposes the context it is given.
    private UmbracoAIAgentDbContext CreateContext()
    {
        DbContextOptions<UmbracoAIAgentDbContext> options = new DbContextOptionsBuilder<UmbracoAIAgentDbContext>()
            .UseSqlite(_connection, x =>
            {
                x.MigrationsAssembly("Umbraco.AI.Agent.Persistence.Sqlite");
                x.MigrationsHistoryTable(AIConnectionStringResolver.MigrationsHistoryTableName);
            })
            .Options;

        return new UmbracoAIAgentDbContext(options);
    }
}
