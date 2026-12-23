using Moq;

using Shouldly;

using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.Cms.Core;

using Xunit;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Conversations;

/// <summary>
/// The default interface body of the list that takes a query, used by implementations written before it
/// existed: it serves what they already can, and refuses what they can't.
/// </summary>
public class IAIConversationServiceDefaultListTests
{
    [Fact]
    public async Task AQueryTheOlderListCanServe_IsServedByIt()
    {
        var projectId = Guid.NewGuid();
        IReadOnlyList<AIConversation> items = [new AIConversation()];
        var service = new Mock<IAIConversationService> { CallBase = true };
        service
            .Setup(s => s.GetConversationsPagedAsync(10, 5, projectId, "budget", true, It.IsAny<CancellationToken>()))
            .ReturnsAsync((items, 11));

        var result = await service.Object.GetConversationsPagedAsync(
            new AIConversationListQuery { ProjectId = projectId, Search = "budget", IncludeArchived = true }, 10, 5);

        result.ShouldBe((items, 11));
    }

    [Theory]
    [InlineData("Filter")]
    [InlineData("StartedByMe")]
    [InlineData("OrderBy")]
    [InlineData("OrderDirection")]
    public async Task AQueryItCannotServe_IsRefused(string set)
    {
        var query = set switch
        {
            "Filter" => new AIConversationListQuery { Filter = "a" },
            "StartedByMe" => new AIConversationListQuery { StartedByMe = true },
            "OrderBy" => new AIConversationListQuery { OrderBy = AIConversationOrderBy.Name },
            _ => new AIConversationListQuery { OrderDirection = Direction.Ascending },
        };
        var service = new Mock<IAIConversationService> { CallBase = true };

        await Should.ThrowAsync<NotSupportedException>(() => service.Object.GetConversationsPagedAsync(query, 0, 10));
    }
}
