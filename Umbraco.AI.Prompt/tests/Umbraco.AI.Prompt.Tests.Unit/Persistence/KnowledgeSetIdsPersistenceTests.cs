using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

using Moq;

using Shouldly;

using Umbraco.AI.Core.Configuration;
using Umbraco.AI.Core.Versioning;
using Umbraco.AI.Prompt.Core.Prompts;
using Umbraco.AI.Prompt.Persistence;
using Umbraco.AI.Prompt.Persistence.Prompts;

using Xunit;

namespace Umbraco.AI.Prompt.Tests.Unit.Persistence;

/// <summary>
/// A prompt's knowledge set IDs survive a save and reload against the real SQLite migrations, rows that
/// existed before the column read as "no knowledge sets", and versioning snapshots, restores and diffs them.
/// </summary>
public class KnowledgeSetIdsPersistenceTests : IDisposable
{
    private const string PreviousMigration = "20261124190729_UmbracoAIPrompt_AddAllowedUserGroupIds";

    private readonly SqliteConnection _connection;

    public KnowledgeSetIdsPersistenceTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();
    }

    public void Dispose() => _connection.Dispose();

    [Fact]
    public async Task SaveAndReload_KeepsTheKnowledgeSetIdsInOrder()
    {
        var prompt = NewPrompt();
        prompt.KnowledgeSetIds = ["umbraco-engage", "umbraco-commerce"];

        await using (var db = CreateContext())
        {
            await db.Database.MigrateAsync();
            db.Prompts.Add(AIPromptEntityFactory.BuildEntity(prompt));
            await db.SaveChangesAsync();
        }

        await using var reload = CreateContext();
        var entity = await reload.Prompts.AsNoTracking().SingleAsync(e => e.Id == prompt.Id);

        AIPromptEntityFactory.BuildDomain(entity).KnowledgeSetIds.ShouldBe(["umbraco-engage", "umbraco-commerce"]);
    }

    [Fact]
    public void Save_StoresNullWhenTheListIsEmpty()
    {
        AIPromptEntityFactory.BuildEntity(NewPrompt()).KnowledgeSetIds.ShouldBeNull();
    }

    [Fact]
    public async Task ExistingRowsFromBeforeTheColumn_ReadAsEmpty()
    {
        var promptId = Guid.NewGuid();
        await using (var db = CreateContext())
        {
            // Stop one migration short of the new column, then add a row the way an older install has it.
            await db.GetService<IMigrator>().MigrateAsync(PreviousMigration);
            await db.Database.ExecuteSqlRawAsync(
                """
                INSERT INTO umbracoAIPrompt (Id, Alias, Name, Instructions, IsActive, IncludeEntityContext, OptionCount, DisplayMode, DateCreated, DateModified, Version)
                VALUES ({0}, 'legacy', 'Legacy', 'Do it', 1, 1, 1, 0, '2026-01-01 00:00:00', '2026-01-01 00:00:00', 1)
                """,
                promptId);
            await db.Database.MigrateAsync();
        }

        await using var reload = CreateContext();
        var entity = await reload.Prompts.AsNoTracking().SingleAsync(e => e.Id == promptId);

        AIPromptEntityFactory.BuildDomain(entity).KnowledgeSetIds.ShouldBeEmpty();
    }

    [Fact]
    public void Rollback_RestoresTheListFromTheSnapshot()
    {
        var adapter = NewAdapter();
        var prompt = NewPrompt();
        prompt.KnowledgeSetIds = ["umbraco-engage"];

        var restored = (AIPrompt)adapter.RestoreFromSnapshot(adapter.CreateSnapshot(prompt))!;

        restored.KnowledgeSetIds.ShouldBe(["umbraco-engage"]);
    }

    [Fact]
    public void Rollback_ToASnapshotFromBeforeTheFeature_RestoresAnEmptyList()
    {
        var adapter = NewAdapter();
        var snapshot = adapter.CreateSnapshot(NewPrompt());
        var withoutProperty = System.Text.Json.Nodes.JsonNode.Parse(snapshot)!.AsObject();
        withoutProperty.Remove("knowledgeSetIds").ShouldBeTrue();

        var restored = (AIPrompt)adapter.RestoreFromSnapshot(withoutProperty.ToJsonString())!;

        restored.KnowledgeSetIds.ShouldBeEmpty();
    }

    [Fact]
    public void VersionDiff_ReportsAChangeToTheKnowledgeSetIds()
    {
        var adapter = NewAdapter();
        var from = NewPrompt();
        var to = NewPrompt();
        to.KnowledgeSetIds = ["umbraco-engage"];

        var changes = adapter.CompareVersions(from, to);

        changes.ShouldContain(c => c.Path == "KnowledgeSetIds");
    }

    private UmbracoAIPromptDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<UmbracoAIPromptDbContext>()
            .UseSqlite(_connection, x =>
            {
                x.MigrationsAssembly("Umbraco.AI.Prompt.Persistence.Sqlite");
                x.MigrationsHistoryTable(AIConnectionStringResolver.MigrationsHistoryTableName);
            })
            .Options;

        return new UmbracoAIPromptDbContext(options);
    }

    private static IAIVersionableEntityAdapter NewAdapter() =>
        new AIPromptVersionableEntityAdapter(Mock.Of<IAIPromptService>(), Mock.Of<IAIEntityVersionService>());

    private static AIPrompt NewPrompt() => new()
    {
        Id = Guid.NewGuid(),
        Alias = "probe",
        Name = "Probe",
        Instructions = "Do it"
    };
}
