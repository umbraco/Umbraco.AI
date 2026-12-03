namespace Umbraco.AI.Agent.Persistence.Agents;

/// <summary>
/// Leaves agents linked to a template that isn't installed out of an agent query, in the same SQL query.
/// </summary>
internal static class AIAgentTemplateFilter
{
    /// <summary>
    /// Keeps agents that aren't linked to a template, or are linked to one of the given templates. Null
    /// <paramref name="installedTemplateIds"/> applies no filter.
    /// </summary>
    /// <remarks>
    /// The comparison follows the database collation. The agent service stores a template's own spelling of its
    /// ID when an agent is linked, so the IDs match exactly either way.
    /// </remarks>
    public static IQueryable<AIAgentEntity> WhereTemplateInstalled(
        this IQueryable<AIAgentEntity> query,
        IReadOnlyCollection<string>? installedTemplateIds)
    {
        if (installedTemplateIds is null)
        {
            return query;
        }

        var ids = installedTemplateIds.ToArray();
        return query.Where(e => e.TemplateId == null || ids.Contains(e.TemplateId));
    }
}
