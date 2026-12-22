using Microsoft.EntityFrameworkCore;

using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Conversations.Core.Projects;
using Umbraco.Cms.Persistence.EFCore.Scoping;

namespace Umbraco.AI.Agent.Conversations.Persistence.Projects;

/// <summary>
/// EF Core implementation of <see cref="IAIProjectShareRepository"/>.
/// </summary>
internal sealed class EFCoreAIProjectShareRepository : IAIProjectShareRepository
{
    private readonly IEFCoreScopeProvider<UmbracoAIConversationsDbContext> _scopeProvider;

    public EFCoreAIProjectShareRepository(IEFCoreScopeProvider<UmbracoAIConversationsDbContext> scopeProvider)
    {
        _scopeProvider = scopeProvider;
    }

    public async Task<AIProjectShare?> GetActiveShareAsync(
        Guid projectId,
        Guid userKey,
        CancellationToken cancellationToken = default)
    {
        using IEFCoreScope<UmbracoAIConversationsDbContext> scope = _scopeProvider.CreateScope();
        var entity = await scope.ExecuteWithContextAsync(async db =>
            await db.ProjectShares.AsNoTracking()
                .FirstOrDefaultAsync(
                    e => e.ProjectId == projectId &&
                         e.SharedWithUserKey == userKey &&
                         e.DateRevoked == null,
                    cancellationToken));
        scope.Complete();
        return entity is null ? null : BuildDomain(entity);
    }

    private static AIProjectShare BuildDomain(AIProjectShareEntity entity) => new()
    {
        Id = entity.Id,
        ProjectId = entity.ProjectId,
        SharedWithUserKey = entity.SharedWithUserKey,
        SharedByUserKey = entity.SharedByUserKey,
        ScopeMode = (AIConversationShareScopeMode)entity.ScopeMode,
        DateShared = entity.DateShared,
        DateRevoked = entity.DateRevoked,
    };
}
