// MEM-09 — Other packages add their own memory spaces (AC1-AC6)
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Umbraco.AI.Agent.Core.Configuration;
using Umbraco.AI.Agent.Core.Memory;
using Umbraco.AI.Core.RuntimeContext;
using Xunit;

namespace Umbraco.AI.Agent.Tests.Unit.Memory;

// AC1, AC2, AC5: AIMemorySpaceResolverCollection (test resolver first, UserAgentMemorySpaceResolver last).
// AC1's load and save are the provider's (T9) and the remember tool's (T10) use of the resolved space. AC3, AC4: the memory Management API controllers (T14) over the real service.
//
// Pending specs: each body is the intended arrange/act/assert as comments. The builder replaces
// the comments with code and removes the Skip.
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

        // AC1
        // AC1 (T9 loads from the resolved space)
        [Fact(Skip = "Pending")]
        public void Run_LoadsFromTheResolversSpace()
        {
            // When: a run with Test.Key starts
            // Then: memoryBlock.ShouldContain(memoryInTestSpace.Text);
        }

        // AC1 (T10 saves to the resolved space)
        [Fact(Skip = "Pending")]
        public void Remember_SavesToTheResolversSpace()
        {
            // When: remember { layer: "space" } in that run
            // Then: repository.Stored.Single().SpaceType.ShouldBe("test");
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
        public GivenAResolverThatDeniesReadOnSpaceX()
        {
            // Test resolver owns space type X and returns false from its can-read check.
        }

        // AC3
        [Fact(Skip = "Pending")]
        public void GetMemories_ReturnsNotFound()
        {
            // When: GET memories?spaceType=X&spaceKey=...
            // Then: result.ShouldBeAssignableTo<NotFoundResult>();  // or the API's 404 problem result
        }
    }

    public class GivenAResolverThatAllowsReadButDeniesWriteOnSpaceX
    {
        public GivenAResolverThatAllowsReadButDeniesWriteOnSpaceX()
        {
            // Test resolver: can-read true, can-write false; a memory in X.
        }

        // AC4
        [Fact(Skip = "Pending")]
        public void DeleteMemory_ReturnsNotFound()
        {
            // When: DELETE memories/{id}
            // Then: result.ShouldBeAssignableTo<NotFoundResult>();
        }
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

        // AC5
        // AC5 (T14 maps the denied read to a 404 in the controller)
        [Fact(Skip = "Pending")]
        public void GetMemoriesForAnotherUsersSpace_ReturnsNotFound()
        {
            // When: user B calls GET memories?spaceType=user&spaceKey=<A>
            // Then: result.ShouldBeAssignableTo<NotFoundResult>();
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
        public GivenNoResolverOwningSpaceTypeTeam()
        {
            // No resolver in the collection owns space type "team".
        }

        // AC6
        [Fact(Skip = "Pending")]
        public void GetMemoriesForTeam_ReturnsNotFound()
        {
            // When: a user calls GET memories?spaceType=team&spaceKey=<any>
            // Then: result.ShouldBeAssignableTo<NotFoundResult>();
        }
    }

    #endregion
}
