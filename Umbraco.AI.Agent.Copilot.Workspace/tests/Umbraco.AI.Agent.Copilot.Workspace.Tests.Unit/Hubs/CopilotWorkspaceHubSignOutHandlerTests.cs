using Microsoft.Extensions.Logging.Abstractions;

using Moq;

using Shouldly;

using Umbraco.AI.Agent.Copilot.Workspace.Web.Hubs;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Notifications;
using Umbraco.Cms.Core.Services;

using Xunit;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Hubs;

public class CopilotWorkspaceHubSignOutHandlerTests
{
    private readonly CopilotWorkspaceHubConnections _connections = new(NullLogger<CopilotWorkspaceHubConnections>.Instance);
    private readonly Mock<IUserIdKeyResolver> _resolver = new();
    private readonly Guid _user = Guid.NewGuid();
    private readonly List<string> _aborted = [];

    public CopilotWorkspaceHubSignOutHandlerTests()
    {
        _resolver.Setup(r => r.TryGetAsync(7)).ReturnsAsync(Attempt.Succeed(_user));
        _connections.TryAdd("theirs", _user, () => _aborted.Add("theirs"));
        _connections.TryAdd("other", Guid.NewGuid(), () => _aborted.Add("other"));
    }

    private Task SignOutAsync(string? affectedUserId)
        => new CopilotWorkspaceHubSignOutHandler(
                _connections,
                _resolver.Object,
                NullLogger<CopilotWorkspaceHubSignOutHandler>.Instance)
            .HandleAsync(new UserLogoutSuccessNotification("127.0.0.1", affectedUserId, "7"), CancellationToken.None);

    [Fact]
    public async Task SigningOutClosesThatUsersConnections()
    {
        await SignOutAsync("7");

        _aborted.ShouldBe(["theirs"]);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("not-a-number")]
    public async Task AnUnreadableUserIdClosesNothing(string? userId)
    {
        await SignOutAsync(userId);

        _aborted.ShouldBeEmpty();
    }

    [Fact]
    public async Task AFailureDoesNotReachTheSignOut()
    {
        _resolver.Setup(r => r.TryGetAsync(7)).ThrowsAsync(new InvalidOperationException());

        await Should.NotThrowAsync(() => SignOutAsync("7"));
    }
}
