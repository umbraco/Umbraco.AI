using Shouldly;

using Umbraco.AI.Agent.Core.Agents;
using Umbraco.AI.Core.Tools;

using Xunit;

namespace Umbraco.AI.Agent.Tests.Unit.Agents;

/// <summary>
/// User group overrides on backend tools: an allowed scope grants the tools in it to users in that group
/// only, and a deny from any of the user's groups wins, except for system tools.
/// </summary>
public class AIAgentToolHelperTests
{
    private static readonly Guid UsersGroup = Guid.NewGuid();
    private static readonly Guid UsersOtherGroup = Guid.NewGuid();
    private static readonly Guid NotTheUsersGroup = Guid.NewGuid();

    private static readonly AIToolCollection Tools = new(() =>
    [
        new TestTool { Id = "set_value", ScopeId = "content-write" },
        new TestTool { Id = "get_value", ScopeId = "content-read" },
        new TestSystemTool { Id = "system_tool", ScopeId = "content-write" },
    ]);

    [Fact]
    public void ScopeAllowedForTheUsersGroup_GrantsTheToolsInThatScope()
    {
        var agent = Agent(new() { [UsersGroup] = new() { AllowedToolScopeIds = ["content-write"] } });

        var allowed = AIAgentToolHelper.GetAllowedToolIds(agent, Tools, [UsersGroup]);

        allowed.ShouldBe(["system_tool", "set_value"], ignoreOrder: true);
    }

    [Fact]
    public void ScopeAllowedForAnotherGroup_GrantsNothing()
    {
        var agent = Agent(new() { [NotTheUsersGroup] = new() { AllowedToolScopeIds = ["content-write"] } });

        var allowed = AIAgentToolHelper.GetAllowedToolIds(agent, Tools, [UsersGroup]);

        allowed.ShouldBe(["system_tool"]);
    }

    [Fact]
    public void ScopeAllowedForOneOfTheUsersGroups_DeniedByAnother_DenyWins()
    {
        var agent = Agent(new()
        {
            [UsersGroup] = new() { AllowedToolScopeIds = ["content-write", "content-read"] },
            [UsersOtherGroup] = new() { DeniedToolScopeIds = ["content-write"] },
        });

        var allowed = AIAgentToolHelper.GetAllowedToolIds(agent, Tools, [UsersGroup, UsersOtherGroup]);

        allowed.ShouldBe(["system_tool", "get_value"], ignoreOrder: true);
    }

    [Fact]
    public void SystemToolInADeniedScope_StaysAllowed()
    {
        var agent = Agent(new() { [UsersGroup] = new() { DeniedToolScopeIds = ["content-write"] } }, allowedScopes: ["content-write"]);

        var allowed = AIAgentToolHelper.GetAllowedToolIds(agent, Tools, [UsersGroup]);

        allowed.ShouldBe(["system_tool"]);
    }

    private static AIAgent Agent(
        Dictionary<Guid, AIAgentUserGroupPermissions> userGroupPermissions,
        IReadOnlyList<string>? allowedScopes = null)
        => new()
        {
            Id = Guid.NewGuid(),
            Alias = "agent",
            Name = "Agent",
            AgentType = AIAgentType.Standard,
            Config = new AIStandardAgentConfig
            {
                AllowedToolScopeIds = allowedScopes ?? [],
                UserGroupPermissions = userGroupPermissions,
            },
            IsActive = true,
        };

    private class TestTool : IAITool
    {
        public required string Id { get; init; }
        public string Name => Id;
        public string Description => string.Empty;
        public required string ScopeId { get; init; }
        public bool IsDestructive => false;
        public IReadOnlyList<string> Tags => [];
        public Type? ArgsType => null;
        public Task<object> ExecuteAsync(object? args, CancellationToken cancellationToken = default)
            => Task.FromResult<object>("result");
    }

    private sealed class TestSystemTool : TestTool, IAISystemTool
    {
    }
}
