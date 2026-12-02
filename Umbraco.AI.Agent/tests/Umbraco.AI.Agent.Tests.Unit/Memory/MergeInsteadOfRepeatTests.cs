// MEM-05 — Merge instead of repeat (AC1-AC10)
using Shouldly;
using Umbraco.AI.Agent.Core.Memory;
using Xunit;

namespace Umbraco.AI.Agent.Tests.Unit.Memory;

// Real entry point: AIMemoryContextProvider (T11) invoked as AIAgentFactory attaches it, with the real
// AIMemoryService + AIMemoryTools over an in-memory IAIMemoryRepository fake. "The memory block" is the
// text resource the provider appends to Umbraco.AI.AdditionalResources; "the tools" are AIContext.Tools.
// Undo is DELETE /{id} (PLAN guess 1): AC3, AC4 call IAIMemoryService.DeleteMemoryAsync on the new memory.
//
// Pending specs: each body is the intended arrange/act/assert as comments, so this file compiles
// before the types exist. The builder replaces the comments with code and removes the Skip.
public class MergeInsteadOfRepeatTests
{
    #region Happy path

    public class GivenAMemoryInTheBlockThatIsReplaced
    {
        private readonly MemoryToolsHarness _harness = new();
        private readonly AIMemory _a;

        public GivenAMemoryInTheBlockThatIsReplaced()
        {
            _a = _harness.Show(_harness.Memory.Repository.Seed(_harness.Memory.PrivateSpace, text: "Prefers US English"));
            _harness.CallAsync("remember", new { text = "Prefers British English", layer = "space", replaces = new[] { _harness.ShortId(_a) } })
                .GetAwaiter().GetResult();
        }

        // AC1 (the next chat's block loads the space's active memories)
        [Fact]
        public async Task NextChat_MemoryBlockHoldsTheNewMemory()
            => (await _harness.Memory.Service.ListMemoriesAsync(_harness.Memory.PrivateSpace, _harness.Memory.UserKey)).Result!
                .ShouldContain(m => m.Text == "Prefers British English");

        // AC1
        [Fact]
        public async Task NextChat_MemoryBlockDoesNotHoldTheReplacedMemory()
            => (await _harness.Memory.Service.ListMemoriesAsync(_harness.Memory.PrivateSpace, _harness.Memory.UserKey)).Result!
                .ShouldNotContain(m => m.Id == _a.Id);
    }

    public class GivenALayerAt29Of30
    {
        private readonly MemoryServiceHarness _harness = new();
        private readonly AIMemory _a;
        private readonly AIMemory _b;

        public GivenALayerAt29Of30()
        {
            _a = _harness.Repository.Seed(_harness.AboutYou);
            _b = _harness.Repository.Seed(_harness.AboutYou);
            _harness.Repository.SeedMany(_harness.AboutYou, 27);
        }

        // AC2
        [Fact]
        public async Task Merge_LayerCounts28()
        {
            await _harness.Save("merged", _harness.AboutYou, replaces: [_a.Id, _b.Id]);

            _harness.Repository.ActiveCount(_harness.AboutYou).ShouldBe(28);
        }

        [Fact]
        public async Task SaveNotReplacingAnything_Fills30()
        {
            await _harness.Save("one more", _harness.AboutYou);

            _harness.Repository.ActiveCount(_harness.AboutYou).ShouldBe(30);
        }
    }

    public class GivenAMergeWithinTheLast7Days
    {
        private readonly MemoryServiceHarness _harness = new();
        private readonly AIMemory _a;
        private readonly AIMemory _b;
        private readonly AIMemory _c;

        public GivenAMergeWithinTheLast7Days()
        {
            _c = _harness.Repository.Seed(_harness.PrivateSpace);
            var twoDaysAgo = DateTime.UtcNow.AddDays(-2);
            _a = _harness.Repository.Seed(_harness.PrivateSpace, AIMemoryStatus.Replaced, dateModified: twoDaysAgo, replacedById: _c.Id);
            _b = _harness.Repository.Seed(_harness.PrivateSpace, AIMemoryStatus.Replaced, dateModified: twoDaysAgo, replacedById: _c.Id);
        }

        // AC3
        [Fact]
        public async Task Undo_MakesTheFirstReplacedMemoryActive()
        {
            await _harness.Service.DeleteMemoryAsync(_c.Id, _harness.UserKey);

            _harness.Repository.Find(_a.Id)!.Status.ShouldBe(AIMemoryStatus.Active);
        }

        // AC3
        [Fact]
        public async Task Undo_MakesTheSecondReplacedMemoryActive()
        {
            await _harness.Service.DeleteMemoryAsync(_c.Id, _harness.UserKey);

            _harness.Repository.Find(_b.Id)!.Status.ShouldBe(AIMemoryStatus.Active);
        }

        // AC4
        [Fact]
        public async Task Undo_RemovesTheNewMemory()
        {
            await _harness.Service.DeleteMemoryAsync(_c.Id, _harness.UserKey);

            _harness.Repository.Find(_c.Id).ShouldBeNull();
        }
    }

    public class GivenAMergeThatReplacedAMemory8DaysAgo
    {
        private readonly MemoryServiceHarness _harness = new();

        // R22: only what is still inside its 7 days comes back
        [Fact]
        public async Task Undo_DoesNotBringBackAnExpiredReplacedMemory()
        {
            var c = _harness.Repository.Seed(_harness.PrivateSpace);
            var old = _harness.Repository.Seed(_harness.PrivateSpace, AIMemoryStatus.Replaced, dateModified: DateTime.UtcNow.AddDays(-8), replacedById: c.Id);

            await _harness.Service.DeleteMemoryAsync(c.Id, _harness.UserKey);

            _harness.Repository.Find(old.Id).ShouldBeNull();
        }
    }

    #endregion

    #region Sad path

    public class GivenAnIdTheSpaceDoesNotHold
    {
        private readonly MemoryServiceHarness _harness = new();
        private readonly Guid _unknown = Guid.NewGuid();

        // AC5
        [Fact]
        public async Task Save_IsRefusedWithAReason()
            => (await _harness.Save("merged", replaces: [_unknown])).Status.ShouldBe(AIMemoryOperationStatus.InvalidReplaces);

        // AC6
        [Fact]
        public async Task Save_ChangesNothing()
        {
            _harness.Repository.Seed(_harness.PrivateSpace);
            var before = _harness.Repository.Snapshot();

            await _harness.Save("merged", replaces: [_unknown]);

            _harness.Repository.Snapshot().ShouldBe(before);
        }
    }

    public class GivenAnAboutYouMemoryAndASaveToTheSpaceReplacingIt
    {
        private readonly MemoryServiceHarness _harness = new();
        private readonly AIMemory _aboutYou;

        public GivenAnAboutYouMemoryAndASaveToTheSpaceReplacingIt()
            => _aboutYou = _harness.Repository.Seed(_harness.AboutYou);

        // AC7
        [Fact]
        public async Task Save_IsRefusedWithAReason()
            => (await _harness.Save("merged", _harness.PrivateSpace, replaces: [_aboutYou.Id])).Status.ShouldBe(AIMemoryOperationStatus.InvalidReplaces);

        // AC8
        [Fact]
        public async Task Save_ChangesNothing()
        {
            var before = _harness.Repository.Snapshot();

            await _harness.Save("merged", _harness.PrivateSpace, replaces: [_aboutYou.Id]);

            _harness.Repository.Snapshot().ShouldBe(before);
        }
    }

    public class GivenElevenMemoriesInOneLayer
    {
        private readonly MemoryServiceHarness _harness = new();
        private readonly Guid[] _ids;

        public GivenElevenMemoriesInOneLayer()
            => _ids = Enumerable.Range(0, 11).Select(_ => _harness.Repository.Seed(_harness.PrivateSpace).Id).ToArray();

        // AC9
        [Fact]
        public async Task Save_ReplacingAll11_IsRefusedWithAReason()
            => (await _harness.Save("merged", replaces: _ids)).Status.ShouldBe(AIMemoryOperationStatus.InvalidReplaces);

        [Fact]
        public async Task Save_ReplacingTen_Succeeds()
            => (await _harness.Save("merged", replaces: _ids.Take(10).ToArray())).Status.ShouldBe(AIMemoryOperationStatus.Success);
    }

    public class GivenAForgottenMemory
    {
        private readonly MemoryServiceHarness _harness = new();

        // R20: only active memories can be replaced
        [Fact]
        public async Task Save_ReplacingIt_IsRefused()
        {
            var forgotten = _harness.Repository.Seed(_harness.PrivateSpace, AIMemoryStatus.Forgotten);

            (await _harness.Save("merged", replaces: [forgotten.Id])).Status.ShouldBe(AIMemoryOperationStatus.InvalidReplaces);
        }
    }

    public class GivenAMergeThatReplaced3MemoriesAndTheLayerSinceFilled
    {
        private readonly MemoryServiceHarness _harness = new();
        private readonly AIMemory _merged;
        private readonly IReadOnlyList<string> _before;

        public GivenAMergeThatReplaced3MemoriesAndTheLayerSinceFilled()
        {
            _merged = _harness.Repository.Seed(_harness.PrivateSpace);
            for (var i = 0; i < 3; i++)
            {
                _harness.Repository.Seed(_harness.PrivateSpace, AIMemoryStatus.Replaced, dateModified: DateTime.UtcNow.AddDays(-1), replacedById: _merged.Id);
            }

            _harness.Repository.SeedMany(_harness.PrivateSpace, 49);
            _before = _harness.Repository.Snapshot();
        }

        // AC10
        [Fact]
        public async Task Undo_IsRefusedWithMemoryIsFull()
            => (await _harness.Service.DeleteMemoryAsync(_merged.Id, _harness.UserKey)).Status.ShouldBe(AIMemoryOperationStatus.Full);

        // AC10
        [Fact]
        public async Task Undo_ChangesNothing()
        {
            await _harness.Service.DeleteMemoryAsync(_merged.Id, _harness.UserKey);

            _harness.Repository.Snapshot().ShouldBe(_before);
        }
    }

    #endregion
}
