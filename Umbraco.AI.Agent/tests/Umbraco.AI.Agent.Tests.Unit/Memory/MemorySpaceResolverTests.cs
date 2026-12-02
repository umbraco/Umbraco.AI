// MEM-09 — Other packages add their own memory spaces (AC1-AC6)
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Mvc;
using Shouldly;
using Umbraco.AI.Agent.Core.Configuration;
using Umbraco.AI.Agent.Core.Memory;
using Umbraco.AI.Core.RuntimeContext;
using Xunit;

namespace Umbraco.AI.Agent.Tests.Unit.Memory;

// AC1, AC2, AC5: AIMemorySpaceResolverCollection (test resolver first, UserAgentMemorySpaceResolver last).
// AC1's load and save are the provider's (T9) and the remember tool's (T10) use of the resolved space. AC3, AC4: the memory Management API controllers (T14) over the real service.
public class MemorySpaceResolverTests
{
    private const string TestKey = "Test.Key";

    private abstract class TestResolver(string spaceType, bool claims) : IAIMemorySpaceResolver
    {
        public IReadOnlyCollection<string> SpaceTypes { get; } = [spaceType];

        public Task<AIMemorySpace?> ResolveSpaceAsync(AIMemorySpaceRunContext context, CancellationToken cancellationToken = default)
            => Task.FromResult<AIMemorySpace?>(claims && context.RuntimeContext.TryGetValue<Guid>(TestKey, out var key)
                ? new AIMemorySpace(spaceType, key)
                : null);

        public Task<bool> CanReadSpaceAsync(AIMemorySpace space, Guid userKey, CancellationToken cancellationToken = default)
            => Task.FromResult(true);

        public Task<bool> CanWriteSpaceAsync(AIMemorySpace space, Guid userKey, CancellationToken cancellationToken = default)
            => Task.FromResult(true);
    }

    private sealed class ClaimingResolver() : TestResolver("test", claims: true);

    private sealed class PassingResolver() : TestResolver("test", claims: false);

    // Owns space type "x" and answers access as told.
    private sealed class AccessResolver(bool canRead, bool canWrite) : IAIMemorySpaceResolver
    {
        public IReadOnlyCollection<string> SpaceTypes { get; } = ["x"];

        public Task<AIMemorySpace?> ResolveSpaceAsync(AIMemorySpaceRunContext context, CancellationToken cancellationToken = default)
            => Task.FromResult<AIMemorySpace?>(null);

        public Task<bool> CanReadSpaceAsync(AIMemorySpace space, Guid userKey, CancellationToken cancellationToken = default)
            => Task.FromResult(canRead);

        public Task<bool> CanWriteSpaceAsync(AIMemorySpace space, Guid userKey, CancellationToken cancellationToken = default)
            => Task.FromResult(canWrite);
    }

    // The real default registration, with the test resolver inserted before the fallback, as an add-on does.
    private static AIMemorySpaceResolverCollection BuildCollection(bool testResolverClaims)
    {
        var builder = new AIMemorySpaceResolverCollectionBuilder();
        UmbracoBuilderExtensions.AddDefaultAIMemorySpaceResolvers(builder);
        if (testResolverClaims)
        {
            builder.InsertBefore<UserAgentMemorySpaceResolver, ClaimingResolver>();
        }
        else
        {
            builder.InsertBefore<UserAgentMemorySpaceResolver, PassingResolver>();
        }

        var services = new ServiceCollection();
        builder.RegisterWith(services);
        return services.BuildServiceProvider().GetRequiredService<AIMemorySpaceResolverCollection>();
    }

    #region Happy path

    public class GivenAResolverThatClaimsRunsWithTestKey
    {
        public GivenAResolverThatClaimsRunsWithTestKey()
        {
            _collection = BuildCollection(testResolverClaims: true);
            var runtimeContext = new AIRuntimeContext([]);
            runtimeContext.SetValue(TestKey, _testKey);
            _context = new AIMemorySpaceRunContext { AgentId = Guid.NewGuid(), UserKey = Guid.NewGuid(), RuntimeContext = runtimeContext };
        }

        private readonly AIMemorySpaceResolverCollection _collection;
        private readonly AIMemorySpaceRunContext _context;
        private readonly Guid _testKey = Guid.NewGuid();

        // AC1
        [Fact]
        public async Task Run_ResolvesTheResolversSpace_ForLoading()
            => (await _collection.ResolveSpaceAsync(_context)).ShouldBe(new AIMemorySpace("test", _testKey));

        // AC1 (the service lists from the resolved space)
        [Fact]
        public async Task Run_LoadsFromTheResolversSpace()
        {
            var harness = new MemoryServiceHarness(new ClaimingResolver());
            var space = (await _collection.ResolveSpaceAsync(_context))!;
            var stored = harness.Repository.Seed(space);

            (await harness.Service.ListMemoriesAsync(space, harness.UserKey)).Result!.Single().Id.ShouldBe(stored.Id);
        }

        // AC1 (the remember tool saves to the resolved space)
        [Fact]
        public async Task Remember_SavesToTheResolversSpace()
        {
            var memory = new MemoryServiceHarness(new ClaimingResolver());
            var space = (await _collection.ResolveSpaceAsync(_context))!;
            var tools = new MemoryToolsHarness(space, memory: memory);

            await tools.CallAsync("remember", new { text = "Prefers British English", layer = "space" });

            memory.Repository.Stored.Single().SpaceType.ShouldBe("test");
        }
    }

    public class GivenAResolverThatClaimsNothing
    {
        public GivenAResolverThatClaimsNothing()
        {
            _collection = BuildCollection(testResolverClaims: false);
            var runtimeContext = new AIRuntimeContext([]);
            runtimeContext.SetValue(TestKey, Guid.NewGuid());
            _context = new AIMemorySpaceRunContext { AgentId = _agentId, UserKey = _userKey, RuntimeContext = runtimeContext };
        }

        private readonly AIMemorySpaceResolverCollection _collection;
        private readonly AIMemorySpaceRunContext _context;
        private readonly Guid _agentId = Guid.NewGuid();
        private readonly Guid _userKey = Guid.NewGuid();

        // AC2
        [Fact]
        public async Task PrivateChat_FallsBackToUserAgent()
            => (await _collection.ResolveSpaceAsync(_context)).ShouldBe(new AIMemorySpace("user-agent", _userKey, _agentId));
    }

    #endregion

    #region Sad path

    public class GivenAResolverThatDeniesReadOnSpaceX
    {
        private readonly MemoryServiceHarness _harness = new(new AccessResolver(canRead: false, canWrite: false));

        // AC3 (the API turns the NotFound status into a 404)
        [Fact]
        public async Task ListMemories_IsNotFound()
        {
            var space = new AIMemorySpace("x", Guid.NewGuid());
            _harness.Repository.Seed(space);

            (await _harness.Service.ListMemoriesAsync(space, _harness.UserKey)).Status.ShouldBe(AIMemoryOperationStatus.NotFound);
        }

        [Fact]
        public async Task GetMemory_IsNotFound()
        {
            var memory = _harness.Repository.Seed(new AIMemorySpace("x", Guid.NewGuid()));

            (await _harness.Service.GetMemoryAsync(memory.Id, _harness.UserKey)).Status.ShouldBe(AIMemoryOperationStatus.NotFound);
        }
    }
    public class GivenAResolverThatAllowsReadButDeniesWriteOnSpaceX
    {
        private readonly MemoryServiceHarness _harness = new(new AccessResolver(canRead: true, canWrite: false));
        private readonly AIMemory _memory;

        public GivenAResolverThatAllowsReadButDeniesWriteOnSpaceX()
            => _memory = _harness.Repository.Seed(new AIMemorySpace("x", Guid.NewGuid()));

        // AC4
        [Fact]
        public async Task DeleteMemory_IsNotFound()
            => (await _harness.Service.DeleteMemoryAsync(_memory.Id, _harness.UserKey)).Status.ShouldBe(AIMemoryOperationStatus.NotFound);

        // AC4
        [Fact]
        public async Task DeleteMemory_KeepsTheMemory()
        {
            await _harness.Service.DeleteMemoryAsync(_memory.Id, _harness.UserKey);

            _harness.Repository.Find(_memory.Id).ShouldNotBeNull();
        }

        [Fact]
        public async Task GetMemory_Succeeds()
            => (await _harness.Service.GetMemoryAsync(_memory.Id, _harness.UserKey)).Status.ShouldBe(AIMemoryOperationStatus.Success);

        [Fact]
        public async Task SaveMemory_IsNotFound()
            => (await _harness.Save("new", new AIMemorySpace("x", _memory.SpaceKey))).Status.ShouldBe(AIMemoryOperationStatus.NotFound);
    }
    public class GivenUserASAboutYouMemories
    {
        public GivenUserASAboutYouMemories()
        {
            _collection = BuildCollection(testResolverClaims: false);
        }

        private readonly AIMemorySpaceResolverCollection _collection;
        private readonly Guid _userA = Guid.NewGuid();
        private readonly Guid _userB = Guid.NewGuid();

        // AC5 (the controller maps the denied read to a 404)
        [Fact]
        public async Task GetMemoriesForAnotherUsersSpace_ReturnsNotFound()
        {
            var harness = new MemoryApiHarness();
            harness.Repository.Seed(new AIMemorySpace(AIMemorySpaceTypes.User, _userA));

            (await harness.Space().GetMemoriesBySpace(AIMemorySpaceTypes.User, _userA)).ShouldBeOfType<NotFoundObjectResult>();
        }

        [Fact]
        public async Task GetAnotherUsersMemoryById_ReturnsNotFound()
        {
            var harness = new MemoryApiHarness();
            var theirs = harness.Repository.Seed(new AIMemorySpace(AIMemorySpaceTypes.User, _userA));

            (await harness.ById().GetMemoryById(theirs.Id)).ShouldBeOfType<NotFoundObjectResult>();
        }

        [Fact]
        public async Task DeleteAnotherUsersMemory_ReturnsNotFoundAndKeepsIt()
        {
            var harness = new MemoryApiHarness();
            var theirs = harness.Repository.Seed(new AIMemorySpace(AIMemorySpaceTypes.UserAgent, _userA, Guid.NewGuid()));

            (await harness.Delete().DeleteMemory(theirs.Id)).ShouldBeOfType<NotFoundObjectResult>();
            harness.Repository.Find(theirs.Id).ShouldNotBeNull();
        }

        // AC5 (resolver level: the owner denies the read)
        [Fact]
        public async Task AnotherUser_CannotReadTheSpace()
        {
            var space = new AIMemorySpace(AIMemorySpaceTypes.User, _userA);
            var owner = _collection.FindOwner(space.SpaceType);

            owner.ShouldNotBeNull();
            (await owner.CanReadSpaceAsync(space, _userB)).ShouldBeFalse();
        }

        [Fact]
        public async Task SpaceTypeItDoesNotOwn_IsDenied()
        {
            var space = new AIMemorySpace("test", _userA);
            var resolver = new UserAgentMemorySpaceResolver();

            (await resolver.CanReadSpaceAsync(space, _userA)).ShouldBeFalse();
            (await resolver.CanWriteSpaceAsync(space, _userA)).ShouldBeFalse();
        }

        [Fact]
        public async Task TheOwner_CanReadTheSpace()
        {
            var space = new AIMemorySpace(AIMemorySpaceTypes.User, _userA);

            (await _collection.FindOwner(space.SpaceType)!.CanReadSpaceAsync(space, _userA)).ShouldBeTrue();
        }
    }

    public class GivenNoResolverOwningSpaceTypeTeam
    {
        private readonly MemoryServiceHarness _harness = new();

        // AC6
        [Fact]
        public async Task ListMemoriesForTeam_IsNotFound()
            => (await _harness.Service.ListMemoriesAsync(new AIMemorySpace("team", Guid.NewGuid()), _harness.UserKey))
                .Status.ShouldBe(AIMemoryOperationStatus.NotFound);

        [Fact]
        public async Task GetAMemoryInTeam_IsNotFound()
        {
            var memory = _harness.Repository.Seed(new AIMemorySpace("team", Guid.NewGuid()));

            (await _harness.Service.GetMemoryAsync(memory.Id, _harness.UserKey)).Status.ShouldBe(AIMemoryOperationStatus.NotFound);
        }
    }
    #endregion
}
