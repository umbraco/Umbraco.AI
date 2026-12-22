using Microsoft.EntityFrameworkCore;

using NUnit.Framework;

using Shouldly;

using Umbraco.AI.Agent.Conversations.Extensions;
using Umbraco.AI.Agent.Conversations.Persistence;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Integration;

/// <summary>
/// The SQL behind the chat list. A CASE in the WHERE stops SQL Server seeking an index, so every user would
/// pay a scan of every chat. Nothing connects to a server.
/// </summary>
[TestFixture]
internal sealed class ConversationListQueryTests
{
    [Test]
    public void OneProjectIsReadStraightFromItsIndex()
    {
        var options = new DbContextOptionsBuilder<UmbracoAIConversationsDbContext>();
        UmbracoAIConversationsDbContext.ConfigureProvider(options, "Server=unused", "Microsoft.Data.SqlClient");
        using var db = new UmbracoAIConversationsDbContext(options.Options);

        string sql = db.ListedConversations(Guid.NewGuid(), Guid.NewGuid()).ToQueryString();

        sql.ShouldContain("[ProjectId] = @", Case.Sensitive);
        sql.ShouldNotContain("[Id] IN (", Case.Sensitive);
    }

    [Test]
    public void TheListIsFilteredWithoutACase()
    {
        var options = new DbContextOptionsBuilder<UmbracoAIConversationsDbContext>();
        UmbracoAIConversationsDbContext.ConfigureProvider(options, "Server=unused", "Microsoft.Data.SqlClient");
        using var db = new UmbracoAIConversationsDbContext(options.Options);

        string sql = db.ListedConversations(Guid.NewGuid()).ToQueryString();

        sql.ShouldContain("WHERE", Case.Sensitive);
        sql.ShouldNotContain("CASE", Case.Sensitive);
    }
}
