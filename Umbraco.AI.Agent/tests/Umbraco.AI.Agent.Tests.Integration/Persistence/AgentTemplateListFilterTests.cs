using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

using Shouldly;

using Umbraco.AI.Agent.Core.Agents;
using Umbraco.AI.Agent.Persistence;
using Umbraco.AI.Agent.Persistence.Agents;
using Umbraco.AI.Agent.Tests.Integration.Fixtures;
using Umbraco.AI.Core.Configuration;

using Xunit;

namespace Umbraco.AI.Agent.Tests.Integration.Persistence;

/// <summary>
/// The agent list queries leave out agents linked to a template that isn't installed, in the same SQL query,
/// against the real SQLite migrations.
/// </summary>
public class AgentTemplateListFilterTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly EFCoreAIAgentRepository _repository;

    public AgentTemplateListFilterTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        using (var db = CreateContext())
        {
            db.Database.Migrate();
        }

        _repository = new EFCoreAIAgentRepository(new TestEFCoreScopeProvider(CreateContext));
    }

    public void Dispose() => _connection.Dispose();

    [Fact]
    public async Task GetPaged_WithInstalledTemplates_LeavesOutAgentsWhoseTemplateIsMissing()
    {
        var plain = await SeedAsync("plain", templateId: null);
        var linked = await SeedAsync("linked", templateId: "seo-reviewer");
        await SeedAsync("orphan", templateId: "removed-template");

        var (items, total) = await _repository.GetPagedAsync(0, 10, installedTemplateIds: ["seo-reviewer"]);

        items.Select(a => a.Id).ShouldBe([linked, plain], ignoreOrder: true);
        total.ShouldBe(2);
    }

    [Fact]
    public async Task GetPaged_WithNoTemplatesInstalled_KeepsOnlyAgentsThatAreNotLinked()
    {
        var plain = await SeedAsync("plain", templateId: null);
        await SeedAsync("linked", templateId: "seo-reviewer");

        var (items, total) = await _repository.GetPagedAsync(0, 10, installedTemplateIds: []);

        items.Select(a => a.Id).ShouldBe([plain]);
        total.ShouldBe(1);
    }

    [Fact]
    public async Task GetPaged_WithoutTheFilter_KeepsEveryAgent()
    {
        await SeedAsync("plain", templateId: null);
        await SeedAsync("orphan", templateId: "removed-template");

        var (_, total) = await _repository.GetPagedAsync(0, 10);

        total.ShouldBe(2);
    }

    [Fact]
    public async Task GetBySurface_WithInstalledTemplates_LeavesOutAgentsWhoseTemplateIsMissing()
    {
        var linked = await SeedAsync("linked", templateId: "seo-reviewer");
        await SeedAsync("orphan", templateId: "removed-template");

        var listed = await _repository.GetBySurfaceAsync("copilot", installedTemplateIds: ["seo-reviewer"]);

        listed.Select(a => a.Id).ShouldBe([linked]);
    }

    private async Task<Guid> SeedAsync(string alias, string? templateId)
    {
        var agent = new AIAgent
        {
            Id = Guid.NewGuid(),
            Alias = alias,
            Name = alias,
            ProfileId = Guid.NewGuid(),
            Config = new AIStandardAgentConfig(),
            IsActive = true,
            SurfaceIds = ["copilot"],
            TemplateId = templateId,
        };

        await using var db = CreateContext();
        db.Agents.Add(AIAgentEntityFactory.BuildEntity(agent));
        await db.SaveChangesAsync();
        return agent.Id;
    }

    private UmbracoAIAgentDbContext CreateContext()
        => new(new DbContextOptionsBuilder<UmbracoAIAgentDbContext>()
            .UseSqlite(_connection, x =>
            {
                x.MigrationsAssembly("Umbraco.AI.Agent.Persistence.Sqlite");
                x.MigrationsHistoryTable(AIConnectionStringResolver.MigrationsHistoryTableName);
            })
            .Options);
}
