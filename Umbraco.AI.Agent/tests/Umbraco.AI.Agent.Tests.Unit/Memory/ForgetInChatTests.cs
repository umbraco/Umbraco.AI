// MEM-07 — Forget in chat (AC1-AC11)
using Shouldly;
using Umbraco.AI.Agent.Core.Memory;
using Xunit;

namespace Umbraco.AI.Agent.Tests.Unit.Memory;

// Real entry point: AIMemoryContextProvider (T11) invoked as AIAgentFactory attaches it, with the real
// AIMemoryService + AIMemoryTools over an in-memory IAIMemoryRepository fake. "The memory block" is the
// text resource the provider appends to Umbraco.AI.AdditionalResources; "the tools" are AIContext.Tools.
//
// Pending specs: each body is the intended arrange/act/assert as comments, so this file compiles
// before the types exist. The builder replaces the comments with code and removes the Skip.
public class ForgetInChatTests
{
    #region Happy path

    public class GivenAMemoryInTheBlock
    {
        public GivenAMemoryInTheBlock()
        {
            // Memory A injected into the run's block.
        }

        // AC1
        [Fact(Skip = "Pending")]
        public void Forget_ReturnsForgotten()
        {
            // When: forget { id: A short id }
            // Then: result.Status.ShouldBe("forgotten");
        }

        // AC2
        [Fact(Skip = "Pending")]
        public void Forget_SetsStatusForgotten()
        {
            // When: forget { id: A short id }
            // Then: repository.Find(A.Id).Status.ShouldBe(AIMemoryStatus.Forgotten);
        }

        // AC2
        [Fact(Skip = "Pending")]
        public void NextRun_MemoryBlockDoesNotHoldIt()
        {
            // When: forget { id: A short id }, then the next run starts
            // Then: nextRunMemoryBlock.ShouldNotContain(A.Text);
        }
    }

    public class GivenMemoryAForgottenTwoDaysAgo
    {
        private readonly MemoryServiceHarness _harness = new();
        private readonly AIMemory _a;

        public GivenMemoryAForgottenTwoDaysAgo()
            => _a = _harness.Repository.Seed(_harness.PrivateSpace, AIMemoryStatus.Forgotten, dateModified: DateTime.UtcNow.AddDays(-2));

        // AC8
        [Fact]
        public async Task Restore_MakesItActive()
        {
            await _harness.Service.RestoreMemoryAsync(_a.Id, _harness.UserKey);

            _harness.Repository.Find(_a.Id)!.Status.ShouldBe(AIMemoryStatus.Active);
        }

        // AC8 (the next run's block loads the space's active memories)
        [Fact]
        public async Task Restore_ListsItAgain()
        {
            await _harness.Service.RestoreMemoryAsync(_a.Id, _harness.UserKey);

            (await _harness.Service.ListMemoriesAsync(_harness.PrivateSpace, _harness.UserKey)).Result!.ShouldContain(m => m.Id == _a.Id);
        }
    }

    public class GivenAMemoryThatIsActive
    {
        private readonly MemoryServiceHarness _harness = new();
        private readonly AIMemory _a;

        public GivenAMemoryThatIsActive() => _a = _harness.Repository.Seed(_harness.PrivateSpace);

        // AC2 (service side of forget)
        [Fact]
        public async Task Forget_SetsStatusForgotten()
        {
            await _harness.Service.ForgetMemoryAsync(_a.Id, _harness.UserKey);

            _harness.Repository.Find(_a.Id)!.Status.ShouldBe(AIMemoryStatus.Forgotten);
        }

        // AC2
        [Fact]
        public async Task Forget_NoLongerListsIt()
        {
            await _harness.Service.ForgetMemoryAsync(_a.Id, _harness.UserKey);

            (await _harness.Service.ListMemoriesAsync(_harness.PrivateSpace, _harness.UserKey)).Result!.ShouldNotContain(m => m.Id == _a.Id);
        }

        [Fact]
        public async Task Restore_OfAnActiveMemory_IsNotFound()
            => (await _harness.Service.RestoreMemoryAsync(_a.Id, _harness.UserKey)).Status.ShouldBe(AIMemoryOperationStatus.NotFound);
    }

    public class GivenAFullLayerWithAForgottenMemory
    {
        private readonly MemoryServiceHarness _harness = new();

        // AC11
        [Fact]
        public async Task ForgetOneThenSave_Succeeds()
        {
            _harness.Repository.SeedMany(_harness.PrivateSpace, 49);
            var last = _harness.Repository.Seed(_harness.PrivateSpace);
            await _harness.Service.ForgetMemoryAsync(last.Id, _harness.UserKey);

            (await _harness.Save("new")).Status.ShouldBe(AIMemoryOperationStatus.Success);
        }
    }
    #endregion

    #region Sad path

    public class GivenAnIdNotInTheBlock
    {
        public GivenAnIdNotInTheBlock()
        {
            // A short id matching nothing the run can see.
        }

        // AC3
        [Fact(Skip = "Pending")]
        public void Forget_ReturnsNotFound()
        {
            // When: forget { id }
            // Then: result.Status.ShouldBe("not_found");
        }
    }

    public class GivenAShortIdThatMatchesAnotherUsersMemory
    {
        public GivenAShortIdThatMatchesAnotherUsersMemory()
        {
            // User 2 owns a memory whose short id is passed by user 1's run.
        }

        // AC4
        [Fact(Skip = "Pending")]
        public void Forget_ReturnsNotFound()
        {
            // When: forget { id }
            // Then: result.Status.ShouldBe("not_found");
        }
    }

    public class GivenTwoMemoriesWhoseIdsShareTheirFirst8Characters
    {
        public GivenTwoMemoriesWhoseIdsShareTheirFirst8Characters()
        {
            // Two of the run's memories with Guids that share their first 8 hex characters.
        }

        // AC5
        [Fact(Skip = "Pending")]
        public void TheirShortIds_Differ()
        {
            // When: the memory block is built (AIShortIdMap over the run's memories)
            // Then: shortIdA.ShouldNotBe(shortIdB);
        }
    }

    public class GivenAShortIdThatMatchesTwoOfTheRunsMemories
    {
        public GivenAShortIdThatMatchesTwoOfTheRunsMemories()
        {
            // An 8-character id that is a prefix of two memories this run can see.
        }

        // AC6
        [Fact(Skip = "Pending")]
        public void Forget_ReturnsNotFound()
        {
            // When: forget { id }
            // Then: result.Status.ShouldBe("not_found");
        }

        // AC7
        [Fact(Skip = "Pending")]
        public void Forget_LeavesBothMemoriesStored()
        {
            // When: forget { id }
            // Then: repository.Count().ShouldBe(2);
        }
    }

    public class GivenAForgottenMemoryWhoseLayerIsNowFull
    {
        private readonly MemoryServiceHarness _harness = new();
        private readonly AIMemory _a;

        public GivenAForgottenMemoryWhoseLayerIsNowFull()
        {
            _a = _harness.Repository.Seed(_harness.PrivateSpace, AIMemoryStatus.Forgotten);
            _harness.Repository.SeedMany(_harness.PrivateSpace, 50);
        }

        // AC9
        [Fact]
        public async Task Restore_IsRefused()
            => (await _harness.Service.RestoreMemoryAsync(_a.Id, _harness.UserKey)).Status.ShouldBe(AIMemoryOperationStatus.Full);

        // AC9
        [Fact]
        public async Task Restore_LeavesItForgotten()
        {
            await _harness.Service.RestoreMemoryAsync(_a.Id, _harness.UserKey);

            _harness.Repository.Find(_a.Id)!.Status.ShouldBe(AIMemoryStatus.Forgotten);
        }
    }
    public class GivenAMemoryForgotten8DaysAgo
    {
        private readonly MemoryServiceHarness _harness = new();
        private readonly AIMemory _a;

        public GivenAMemoryForgotten8DaysAgo()
            => _a = _harness.Repository.Seed(_harness.PrivateSpace, AIMemoryStatus.Forgotten, dateModified: DateTime.UtcNow.AddDays(-8));

        // AC10
        [Fact]
        public async Task ListRead_DeletesTheForgottenRow()
        {
            await _harness.Service.ListMemoriesAsync(_harness.PrivateSpace, _harness.UserKey);

            _harness.Repository.Find(_a.Id).ShouldBeNull();
        }

        // AC8: past its 7 days a restore finds nothing
        [Fact]
        public async Task Restore_IsNotFound()
            => (await _harness.Service.RestoreMemoryAsync(_a.Id, _harness.UserKey)).Status.ShouldBe(AIMemoryOperationStatus.NotFound);
    }
    #endregion
}
