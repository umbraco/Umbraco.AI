using Microsoft.Extensions.Logging;

using Umbraco.AI.Core.Contexts.KnowledgeSets;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Sync;

namespace Umbraco.AI.Prompt.Core.Prompts;

/// <summary>
/// Assigns every installed knowledge set, once, to the prompts that existed when the site upgraded to
/// opt-in knowledge sets. See <see cref="AIKnowledgeSetSeedNotificationHandlerBase{TItem}"/>.
/// </summary>
/// <remarks>
/// The cutoff is recorded by <see cref="Migrations.RecordPromptKnowledgeSetSeed"/>. Saves go through the
/// unrestricted writer, so the saved notification fires (Umbraco Deploy rewrites its artifact) without
/// depending on a signed-in user.
/// </remarks>
internal sealed class AIPromptKnowledgeSetSeedNotificationHandler
    : AIKnowledgeSetSeedNotificationHandlerBase<AIPrompt>
{
    /// <summary>
    /// The key-value entry holding the cutoff (round-trip UTC), or <c>done</c> once seeded.
    /// </summary>
    internal const string PromptStateKey = "Umbraco.AI.Prompt.KnowledgeSetSeed";

    private readonly IAIPromptUnrestrictedReader _reader;
    private readonly IAIPromptUnrestrictedWriter _writer;

    public AIPromptKnowledgeSetSeedNotificationHandler(
        IRuntimeState runtimeState,
        IServerRoleAccessor serverRoleAccessor,
        IKeyValueService keyValueService,
        AIKnowledgeSetCollection knowledgeSets,
        IAIPromptUnrestrictedReader reader,
        IAIPromptUnrestrictedWriter writer,
        ILogger<AIPromptKnowledgeSetSeedNotificationHandler> logger)
        : base(runtimeState, serverRoleAccessor, keyValueService, knowledgeSets, logger)
    {
        _reader = reader;
        _writer = writer;
    }

    /// <inheritdoc />
    protected override string StateKey => PromptStateKey;

    /// <inheritdoc />
    protected override string ItemsName => "prompts";

    /// <summary>
    /// Stores the prompt seed's cutoff unless a seed is already pending or done, and returns the stored value.
    /// </summary>
    internal static DateTime RecordCutoff(IKeyValueService keyValueService, DateTime utcNow)
        => RecordCutoff(keyValueService, PromptStateKey, utcNow);

    /// <inheritdoc />
    protected override Task<IEnumerable<AIPrompt>> GetItemsAsync(CancellationToken cancellationToken)
        => _reader.GetPromptsUnrestrictedAsync(cancellationToken);

    /// <inheritdoc />
    protected override Guid GetItemId(AIPrompt item) => item.Id;

    /// <inheritdoc />
    protected override IReadOnlyList<string>? GetKnowledgeSetIds(AIPrompt item) => item.KnowledgeSetIds;

    /// <inheritdoc />
    protected override DateTime GetDateCreated(AIPrompt item) => item.DateCreated;

    /// <inheritdoc />
    protected override void SetKnowledgeSetIds(AIPrompt item, IReadOnlyList<string> knowledgeSetIds)
        => item.KnowledgeSetIds = knowledgeSetIds;

    /// <inheritdoc />
    protected override Task SaveItemAsync(AIPrompt item, CancellationToken cancellationToken)
        => _writer.SavePromptUnrestrictedAsync(item, cancellationToken);
}
