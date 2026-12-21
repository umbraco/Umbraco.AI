using Microsoft.EntityFrameworkCore;

using Umbraco.AI.Core.AuditLog;
using Umbraco.AI.Core.Connections;
using Umbraco.AI.Persistence;
using Umbraco.AI.Persistence.AuditLog;
using Umbraco.AI.Persistence.Connections;
using Umbraco.AI.Tests.Common.Builders;
using Umbraco.AI.Tests.Common.Fixtures;

namespace Umbraco.AI.Tests.Unit.Repositories;

/// <summary>
/// On SQLite the CMS opens transactions deferred. A write scope that reads first takes a WAL snapshot, so
/// when another connection commits before the scope writes, the write fails with SQLITE_BUSY_SNAPSHOT (517).
/// These tests commit from a second connection right after the scope's first command and expect the write
/// to still succeed.
/// </summary>
public class EFCoreSqliteWriteFirstTests : IDisposable
{
    private readonly SqliteWalTestDatabase _database = new();

    public void Dispose() => _database.Dispose();

    private EFCoreAIAuditLogRepository CreateAuditLogRepository() => new(_database.CreateScopeProvider());

    [Fact]
    public async Task AuditLog_SaveAsync_NewEntry_SucceedsWhenAnotherConnectionCommitsFirst()
    {
        // Arrange
        EFCoreAIAuditLogRepository repository = CreateAuditLogRepository();
        var auditLog = new AIAuditLog { StartTime = DateTime.UtcNow, Status = AIAuditLogStatus.Running, ProfileAlias = "p", ProviderId = "fake", ModelId = "m" };
        _database.ArmInterference();

        // Act
        await repository.SaveAsync(auditLog, CancellationToken.None);

        // Assert
        (await _database.WaitForInterferenceAsync()).ShouldBeTrue();
        await using UmbracoAIDbContext verify = _database.CreateContext();
        (await verify.AuditLogs.FindAsync(auditLog.Id)).ShouldNotBeNull();
    }

    [Fact]
    public async Task AuditLog_SaveAsync_ExistingEntry_SucceedsWhenAnotherConnectionCommitsFirst()
    {
        // Arrange
        var id = Guid.NewGuid();
        await using (UmbracoAIDbContext seed = _database.CreateContext())
        {
            seed.AuditLogs.Add(new AIAuditLogEntity
            {
                Id = id,
                StartTime = DateTime.UtcNow,
                Status = (int)AIAuditLogStatus.Running,
                ProfileId = Guid.NewGuid(),
                ProfileAlias = "p",
                ProviderId = "fake",
                ModelId = "m",
            });
            await seed.SaveChangesAsync();
        }

        EFCoreAIAuditLogRepository repository = CreateAuditLogRepository();
        var completed = new AIAuditLog { Id = id, StartTime = DateTime.UtcNow, EndTime = DateTime.UtcNow, Status = AIAuditLogStatus.Succeeded, ProfileAlias = "p", ProviderId = "fake", ModelId = "m" };
        _database.ArmInterference();

        // Act
        await repository.SaveAsync(completed, CancellationToken.None);

        // Assert
        (await _database.WaitForInterferenceAsync()).ShouldBeTrue();
        await using UmbracoAIDbContext verify = _database.CreateContext();
        (await verify.AuditLogs.AsNoTracking().SingleAsync(a => a.Id == id)).Status.ShouldBe((int)AIAuditLogStatus.Succeeded);
    }

    [Fact]
    public async Task Connection_SaveAsync_ExistingConnection_SucceedsWhenAnotherConnectionCommitsFirst()
    {
        // Arrange
        var id = Guid.NewGuid();
        await using (UmbracoAIDbContext seed = _database.CreateContext())
        {
            seed.Connections.Add(new AIConnectionEntity
            {
                Id = id,
                Alias = "original",
                Name = "Original",
                ProviderId = "openai",
                IsActive = true,
                DateCreated = DateTime.UtcNow,
                DateModified = DateTime.UtcNow,
            });
            await seed.SaveChangesAsync();
        }

        var factory = new Mock<IAIConnectionFactory>();
        factory.Setup(f => f.UpdateEntity(It.IsAny<AIConnectionEntity>(), It.IsAny<AIConnection>()))
            .Callback<AIConnectionEntity, AIConnection>((entity, domain) => entity.Name = domain.Name);
        var repository = new EFCoreAIConnectionRepository(_database.CreateScopeProvider(), factory.Object);
        AIConnection updated = new AIConnectionBuilder().WithId(id).WithAlias("original").WithName("Updated").WithProviderId("openai").Build();
        _database.ArmInterference();

        // Act
        await repository.SaveAsync(updated);

        // Assert
        (await _database.WaitForInterferenceAsync()).ShouldBeTrue();
        await using UmbracoAIDbContext verify = _database.CreateContext();
        (await verify.Connections.AsNoTracking().SingleAsync(c => c.Id == id)).Name.ShouldBe("Updated");
    }
}
