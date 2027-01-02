using Moq;

using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Core.Memory;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Conversations;

internal static class TestRedactor
{
    internal static AIMemoryTextRedactor Create(IAIMemoryService? memories = null, params IAIMemorySpaceResolver[] resolvers)
        => new(memories ?? Mock.Of<IAIMemoryService>(), new AIMemorySpaceResolverCollection(() => resolvers));
}
