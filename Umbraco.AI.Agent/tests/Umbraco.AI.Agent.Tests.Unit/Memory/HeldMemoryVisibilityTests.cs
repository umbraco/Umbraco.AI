using Shouldly;

using Umbraco.AI.Agent.Core.Memory;

using Xunit;

namespace Umbraco.AI.Agent.Tests.Unit.Memory;

// A held memory is for the saver to Keep or Discard, so a read-only user of a shared space never sees one.
public class HeldMemoryVisibilityTests
{
    private sealed class SharedSpaceResolver(bool canWrite) : IAIMemorySpaceResolver
    {
        public IReadOnlyCollection<string> SpaceTypes { get; } = ["conversation"];

        public Task<AIMemorySpace?> ResolveSpaceAsync(AIMemorySpaceRunContext context, CancellationToken cancellationToken = default)
            => Task.FromResult<AIMemorySpace?>(null);

        public Task<bool> CanReadSpaceAsync(AIMemorySpace space, Guid userKey, CancellationToken cancellationToken = default)
            => Task.FromResult(true);

        public Task<bool> CanWriteSpaceAsync(AIMemorySpace space, Guid userKey, CancellationToken cancellationToken = default)
            => Task.FromResult(canWrite);
    }

    public class GivenAUserWithWriteAccessToASharedSpace
    {
        private readonly MemoryServiceHarness _harness = new(new SharedSpaceResolver(canWrite: true));
        private readonly AIMemorySpace _space = new("conversation", Guid.NewGuid());

        [Fact]
        public async Task List_IncludesTheHeldMemory()
        {
            var held = _harness.Repository.Seed(_space, AIMemoryStatus.Held);

            (await _harness.Service.ListMemoriesAsync(_space, _harness.UserKey)).Result!.Select(m => m.Id).ShouldContain(held.Id);
        }

        [Fact]
        public async Task Get_ReturnsTheHeldMemory()
        {
            var held = _harness.Repository.Seed(_space, AIMemoryStatus.Held);

            (await _harness.Service.GetMemoryAsync(held.Id, _harness.UserKey)).Success.ShouldBeTrue();
        }
    }

    public class GivenAReadOnlyUserOfASharedSpace
    {
        private readonly MemoryServiceHarness _harness = new(new SharedSpaceResolver(canWrite: false));
        private readonly AIMemorySpace _space = new("conversation", Guid.NewGuid());

        [Fact]
        public async Task List_LeavesTheHeldMemoryOut()
        {
            _harness.Repository.Seed(_space, AIMemoryStatus.Held);

            (await _harness.Service.ListMemoriesAsync(_space, _harness.UserKey)).Result!.ShouldBeEmpty();
        }

        [Fact]
        public async Task List_KeepsTheActiveMemory()
        {
            var active = _harness.Repository.Seed(_space);
            _harness.Repository.Seed(_space, AIMemoryStatus.Held);

            (await _harness.Service.ListMemoriesAsync(_space, _harness.UserKey)).Result!.Select(m => m.Id).ShouldBe([active.Id]);
        }

        [Fact]
        public async Task Get_OfTheHeldMemory_IsNotFound()
        {
            var held = _harness.Repository.Seed(_space, AIMemoryStatus.Held);

            (await _harness.Service.GetMemoryAsync(held.Id, _harness.UserKey)).Status.ShouldBe(AIMemoryOperationStatus.NotFound);
        }

        [Fact]
        public async Task Get_OfTheActiveMemory_Succeeds()
        {
            var active = _harness.Repository.Seed(_space);

            (await _harness.Service.GetMemoryAsync(active.Id, _harness.UserKey)).Success.ShouldBeTrue();
        }
    }
}
