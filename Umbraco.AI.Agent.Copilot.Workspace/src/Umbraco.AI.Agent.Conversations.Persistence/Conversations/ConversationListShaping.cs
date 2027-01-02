using System.Linq.Expressions;
using System.Text;

using Microsoft.EntityFrameworkCore;

using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.Cms.Core;

namespace Umbraco.AI.Agent.Conversations.Persistence.Conversations;

/// <summary>
/// Narrows and sorts the chat list in the database.
/// </summary>
internal static class ConversationListShaping
{
    /// <summary>
    /// Titles containing <paramref name="filter"/>, ignoring case, with every character matched as itself.
    /// </summary>
    internal static IQueryable<AIConversationEntity> WhereTitleContains(
        this IQueryable<AIConversationEntity> query,
        UmbracoAIConversationsDbContext db,
        string filter)
    {
        // No title is longer, and SQLite refuses a very long pattern.
        if (filter.Length > UmbracoAIConversationsDbContext.TitleMaxLength)
        {
            return query.Where(c => false);
        }

        // SQLite's lower() and LIKE only fold A to Z, so "ærø" wouldn't find "Ærø". GLOB takes both cases.
        if (db.Database.IsSqlite())
        {
            var pattern = ToCaseInsensitiveGlob(filter);
            return query.Where(c => c.Title != null && EF.Functions.Glob(c.Title, pattern));
        }

        // Invariant: the request's culture follows the user's language, and Turkish lowers "I" to a dotless one.
        var lowered = filter.ToLowerInvariant();
        return query.Where(c => c.Title != null && c.Title.ToLower().Contains(lowered));
    }

    /// <summary>
    /// Sorts the list, ending on the id so that pages never overlap or skip a row.
    /// </summary>
    internal static IOrderedQueryable<AIConversationEntity> Sorted(
        this IQueryable<AIConversationEntity> query,
        AIConversationOrderBy orderBy,
        Direction? direction)
    {
        var ascending = direction is { } chosen ? chosen == Direction.Ascending : orderBy == AIConversationOrderBy.Name;

        var sorted = orderBy switch
        {
            // SQLite's lower() folds only A to Z, so there "Æ" and "æ" sort apart.
            AIConversationOrderBy.Name => query.SortBy(c => c.Title!.ToLower(), ascending),
            AIConversationOrderBy.Created => query.SortBy(c => c.DateCreated, ascending),
            _ => query.SortBy(c => c.LastMessageAt ?? c.DateCreated, ascending)
                .ThenSortBy(c => c.DateCreated, ascending),
        };

        return sorted.ThenSortBy(c => c.Id, ascending);
    }

    private static IOrderedQueryable<AIConversationEntity> SortBy<TKey>(
        this IQueryable<AIConversationEntity> query,
        Expression<Func<AIConversationEntity, TKey>> key,
        bool ascending)
        => ascending ? query.OrderBy(key) : query.OrderByDescending(key);

    private static IOrderedQueryable<AIConversationEntity> ThenSortBy<TKey>(
        this IOrderedQueryable<AIConversationEntity> query,
        Expression<Func<AIConversationEntity, TKey>> key,
        bool ascending)
        => ascending ? query.ThenBy(key) : query.ThenByDescending(key);

    private static string ToCaseInsensitiveGlob(string value)
    {
        var pattern = new StringBuilder("*");
        foreach (var character in value)
        {
            var lower = char.ToLowerInvariant(character);
            var upper = char.ToUpperInvariant(character);
            if (lower != upper)
            {
                pattern.Append('[').Append(lower).Append(upper).Append(']');
            }
            else if (character is '*' or '?' or '[')
            {
                pattern.Append('[').Append(character).Append(']');
            }
            else
            {
                pattern.Append(character);
            }
        }

        return pattern.Append('*').ToString();
    }
}
