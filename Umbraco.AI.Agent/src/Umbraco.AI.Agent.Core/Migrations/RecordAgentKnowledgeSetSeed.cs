using Microsoft.Extensions.Logging;

using Umbraco.AI.Agent.Core.Agents;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Infrastructure.Migrations;

namespace Umbraco.AI.Agent.Core.Migrations;

/// <summary>
/// Records when the site upgraded to opt-in knowledge sets, so agents that existed before then get every
/// installed knowledge set once.
/// </summary>
/// <remarks>
/// The seed itself runs in <see cref="AIAgentKnowledgeSetSeedNotificationHandler"/> once the site has
/// started: it saves through the agent service so the saved notification (and with it the Umbraco Deploy
/// artifact) is raised, and services that raise notifications aren't safe to call inside a migration.
/// </remarks>
public class RecordAgentKnowledgeSetSeed : AsyncMigrationBase
{
    private readonly IKeyValueService _keyValueService;

    /// <summary>
    /// Initializes a new instance of the <see cref="RecordAgentKnowledgeSetSeed"/> class.
    /// </summary>
    public RecordAgentKnowledgeSetSeed(IMigrationContext context, IKeyValueService keyValueService)
        : base(context)
    {
        _keyValueService = keyValueService;
    }

    /// <inheritdoc/>
    protected override Task MigrateAsync()
    {
        var cutoff = AIAgentKnowledgeSetSeedNotificationHandler.RecordCutoff(_keyValueService, DateTime.UtcNow);
        Logger.LogInformation("Knowledge sets will be assigned to agents created before {Cutoff:O} once the site has started", cutoff);
        return Task.CompletedTask;
    }
}
