using Microsoft.Extensions.Logging.Abstractions;

using Moq;

using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Conversations.Web.Api.Management.Conversations.Mapping;
using Umbraco.AI.Agent.Conversations.Web.Api.Management.Projects.Mapping;
using Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Conversations;
using Umbraco.AI.Agent.Core.Memory;
using Umbraco.Cms.Core.Mapping;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Scoping;
using Umbraco.Cms.Core.Services;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Api.Management.Conversations;

internal static class ConversationEndpointFixture
{
    public static IUmbracoMapper Mapper()
        => new UmbracoMapper(
            new MapDefinitionCollection(() => new IMapDefinition[]
            {
                new ConversationMapDefinition(),
                new ConversationShareMapDefinition(),
                new SharedConversationMapDefinition(),
                new ProjectMapDefinition(),
            }),
            Mock.Of<ICoreScopeProvider>(),
            NullLogger<UmbracoMapper>.Instance);

    // Each known key has the given name; everyone else doesn't exist.
    public static IUserService Users(params (Guid Key, string Name)[] known)
    {
        var users = known.Select(u => Mock.Of<IUser>(x => x.Key == u.Key && x.Name == u.Name)).ToList();
        var service = new Mock<IUserService>();
        service.Setup(s => s.GetAsync(It.IsAny<IEnumerable<Guid>>()))
            .ReturnsAsync((IEnumerable<Guid> keys) => users.Where(u => keys.Contains(u.Key)).ToList());
        return service.Object;
    }

    public static AIConversationShareReadService ReadService(StarterLeftFixture fixture, Guid userKey)
    {
        var security = new Mock<Umbraco.Cms.Core.Security.IBackOfficeSecurity>();
        security.Setup(s => s.CurrentUser).Returns(Mock.Of<IUser>(u => u.Key == userKey));
        return new AIConversationShareReadService(
            fixture.Shares,
            fixture.Conversations,
            Mock.Of<Umbraco.Cms.Core.Security.IBackOfficeSecurityAccessor>(a => a.BackOfficeSecurity == security.Object),
            Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Conversations.TestRedactor.Create(),
            fixture.Access);
    }
}
