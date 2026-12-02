// MEM-21 - Personal context is cleaned up (AC1-AC3)
using Umbraco.AI.Core.Contexts;
using Umbraco.AI.Core.Contexts.ResourceTypes;
using Umbraco.AI.Core.PersonalContext;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Notifications;
using Umbraco.Cms.Core.Security;

namespace Umbraco.AI.Tests.Unit.NotificationHandlers;

// Real entry point: UserDeletedPersonalContextHandler and ContextDeletedPersonalContextHandler
// handling real notifications, over AIPersonalContextService and an in-memory repository fake.
// AC4 is in Umbraco.AI.Deploy.Tests.Unit (PersonalContextNotDeployedTests).
public class PersonalContextCleanUpTests
{
    private static readonly Guid AnnaKey = Guid.NewGuid();
    private static readonly Guid SophieKey = Guid.NewGuid();

    private readonly InMemoryAIPersonalContextRepository _repository = new();
    private readonly AIPersonalContextService _service;

    public PersonalContextCleanUpTests()
    {
        _service = new AIPersonalContextService(
            _repository,
            Mock.Of<IAIContextService>(),
            new AIContextResourceTypeCollection(() => []),
            Mock.Of<IBackOfficeSecurityAccessor>());
    }

    private Task SeedAsync(Guid userKey, IEnumerable<Guid> contextIds, params string[] resourceNames)
        => _repository.SaveAsync(new AIPersonalContext
        {
            UserKey = userKey,
            ContextIds = contextIds.ToList(),
            Resources = resourceNames
                .Select(n => new AIContextResource(Guid.NewGuid()) { ResourceTypeId = "text", Name = n })
                .ToList(),
        });

    private Task DeleteUserAsync(Guid userKey)
    {
        var user = new Mock<IUser>();
        user.SetupGet(u => u.Key).Returns(userKey);
        var notification = new UserDeletedNotification(user.Object, new EventMessages());
        return new UserDeletedPersonalContextHandler(_service).HandleAsync(notification, CancellationToken.None);
    }

    private Task DeleteContextAsync(Guid contextId)
        => new ContextDeletedPersonalContextHandler(_service)
            .HandleAsync(new AIContextDeletedNotification(contextId, new EventMessages()), CancellationToken.None);

    #region Happy path

    // AC1
    [Fact]
    public async Task DeletingAUser_RemovesTheirSet()
    {
        await SeedAsync(AnnaKey, [Guid.NewGuid()], "How I write product pages");

        await DeleteUserAsync(AnnaKey);

        (await _repository.GetByUserKeyAsync(AnnaKey)).ShouldBeNull();
    }

    // AC2
    [Fact]
    public async Task DeletingAContext_DropsItFromEveryList()
    {
        var brandVoice = Guid.NewGuid();
        var other = Guid.NewGuid();
        await SeedAsync(AnnaKey, [brandVoice, other]);
        await SeedAsync(SophieKey, [brandVoice]);

        await DeleteContextAsync(brandVoice);

        var anna = await _repository.GetByUserKeyAsync(AnnaKey);
        var sophie = await _repository.GetByUserKeyAsync(SophieKey);
        anna!.ContextIds.ShouldNotContain(brandVoice);
        anna.ContextIds.ShouldContain(other);
        sophie!.ContextIds.ShouldNotContain(brandVoice);
    }

    // AC3
    [Fact]
    public async Task DeletingAUser_KeepsOtherUsersResources()
    {
        await SeedAsync(AnnaKey, [], "Anna's notes");
        await SeedAsync(SophieKey, [], "Sophie's notes");

        await DeleteUserAsync(AnnaKey);

        var sophie = await _repository.GetByUserKeyAsync(SophieKey);
        sophie!.Resources.ShouldNotBeEmpty();
    }

    #endregion

    #region Edge cases

    [Fact]
    public async Task DeletingAUserWithNoSet_DoesNothing()
    {
        await Should.NotThrowAsync(() => DeleteUserAsync(AnnaKey));
    }

    #endregion
}
