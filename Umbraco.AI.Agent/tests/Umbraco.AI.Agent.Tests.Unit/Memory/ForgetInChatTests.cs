// MEM-07 — Forget in chat (AC1-AC11)
using System.Text.Json;
using Shouldly;
using Umbraco.AI.Agent.Core.Memory;
using Umbraco.AI.Agent.Core.Tools;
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
        private readonly MemoryToolsHarness _harness = new();
        private readonly AIMemory _a;
        private readonly JsonElement _result;

        public GivenAMemoryInTheBlock()
        {
            _a = _harness.Show(_harness.Memory.Repository.Seed(_harness.Memory.PrivateSpace));
            _result = _harness.CallAsync("forget", new { id = _harness.ShortId(_a) }).GetAwaiter().GetResult();
        }

        // AC1
        [Fact]
        public void Forget_ReturnsForgotten()
            => MemoryToolsHarness.Status(_result).ShouldBe("forgotten");

        // AC2
        [Fact]
        public void Forget_SetsStatusForgotten()
            => _harness.Memory.Repository.Find(_a.Id)!.Status.ShouldBe(AIMemoryStatus.Forgotten);

        // AC2 (the next run's block loads the space's active memories)
        [Fact]
        public async Task NextRun_MemoryBlockDoesNotHoldIt()
            => (await _harness.Memory.Service.ListMemoriesAsync(_harness.Memory.PrivateSpace, _harness.Memory.UserKey)).Result!
                .ShouldNotContain(m => m.Id == _a.Id);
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
        private readonly MemoryToolsHarness _harness = new();

        // AC3
        [Fact]
        public async Task Forget_ReturnsNotFound()
        {
            var result = await _harness.CallAsync("forget", new { id = Guid.NewGuid().ToString("N")[..8] });

            MemoryToolsHarness.Status(result).ShouldBe("not_found");
        }
    }

    public class GivenAShortIdThatMatchesAnotherUsersMemory
    {
        private readonly MemoryToolsHarness _harness = new();
        private readonly AIMemory _theirs;

        public GivenAShortIdThatMatchesAnotherUsersMemory()
        {
            _harness.Show(_harness.Memory.Repository.Seed(_harness.Memory.PrivateSpace));
            _theirs = _harness.Memory.Repository.Seed(new AIMemorySpace(AIMemorySpaceTypes.UserAgent, Guid.NewGuid(), _harness.Memory.AgentId));
        }

        // AC4
        [Fact]
        public async Task Forget_ReturnsNotFound()
        {
            var result = await _harness.CallAsync("forget", new { id = _theirs.Id.ToString("N")[..8] });

            MemoryToolsHarness.Status(result).ShouldBe("not_found");
        }

        // AC4: and theirs is left as it was
        [Fact]
        public async Task Forget_LeavesTheirMemoryActive()
        {
            await _harness.CallAsync("forget", new { id = _theirs.Id.ToString("N")[..8] });

            _harness.Memory.Repository.Find(_theirs.Id)!.Status.ShouldBe(AIMemoryStatus.Active);
        }

        // AC4: even when the id is somehow in the run's list, the service refuses another user's memory
        [Fact]
        public async Task Forget_OfAMemoryTheServiceDeniesTheUser_ReturnsNotFound()
        {
            _harness.Show(_theirs);

            var result = await _harness.CallAsync("forget", new { id = _theirs.Id.ToString("N")[..8] });

            MemoryToolsHarness.Status(result).ShouldBe("not_found");
        }
    }

    public class GivenTwoMemoriesWhoseIdsShareTheirFirst8Characters
    {
        private readonly Guid _idA = Guid.Parse("abcdef12-3456-4000-8000-000000000001");
        private readonly Guid _idB = Guid.Parse("abcdef12-3457-4000-8000-000000000001");

        // AC5
        [Fact]
        public void TheirShortIds_Differ()
        {
            var map = new AIShortIdMap([_idA, _idB]);

            map.GetShortId(_idA).ShouldNotBe(map.GetShortId(_idB));
        }

        // AC5: the longer id is only as long as it has to be
        [Fact]
        public void TheirShortIds_AreOnlyLongEnoughToDiffer()
        {
            var map = new AIShortIdMap([_idA, _idB]);

            map.GetShortId(_idA).ShouldBe("abcdef123456");
        }

        // AC5: each short id maps back to its own memory
        [Fact]
        public void TheirShortIds_MapBackToTheirOwnMemory()
        {
            var map = new AIShortIdMap([_idA, _idB]);

            map.ResolveShortId(map.GetShortId(_idB)).Result.ShouldBe(_idB);
        }

        // Memories that share nothing keep the 8 character id
        [Fact]
        public void MemoriesThatDoNotClash_KeepTheFirst8Characters()
        {
            var other = Guid.Parse("12345678-0000-4000-8000-000000000001");
            var map = new AIShortIdMap([_idA, other]);

            map.GetShortId(other).ShouldBe("12345678");
        }
    }

    public class GivenAShortIdThatMatchesTwoOfTheRunsMemories
    {
        private readonly MemoryToolsHarness _harness = new();
        private readonly string _sharedPrefix = "abcdef12";

        public GivenAShortIdThatMatchesTwoOfTheRunsMemories()
        {
            foreach (var suffix in new[] { "1", "2" })
            {
                var memory = _harness.Memory.Repository.Seed(_harness.Memory.PrivateSpace);
                memory = SetId(memory, Guid.Parse($"{_sharedPrefix}-0000-4000-8000-00000000000{suffix}"));
                _harness.Show(memory);
            }
        }

        // The repository fake hands out copies, so re-seed with the id we need.
        private AIMemory SetId(AIMemory seeded, Guid id)
        {
            _harness.Memory.Repository.DeleteAsync(seeded.Id).GetAwaiter().GetResult();
            var row = new AIMemory
            {
                Id = id,
                SpaceType = seeded.SpaceType,
                SpaceKey = seeded.SpaceKey,
                AgentId = seeded.AgentId,
                Text = seeded.Text,
                CreatedByUserKey = seeded.CreatedByUserKey,
                LastConfirmedAt = seeded.LastConfirmedAt,
                DateCreated = seeded.DateCreated,
                DateModified = seeded.DateModified
            };
            _harness.Memory.Repository.AddAsync(row).GetAwaiter().GetResult();
            return row;
        }

        // AC6
        [Fact]
        public async Task Forget_ReturnsNotFound()
        {
            var result = await _harness.CallAsync("forget", new { id = _sharedPrefix });

            (MemoryToolsHarness.Status(result), string.IsNullOrEmpty(MemoryToolsHarness.Reason(result))).ShouldBe(("not_found", false));
        }

        // AC7
        [Fact]
        public async Task Forget_LeavesBothMemoriesStored()
        {
            await _harness.CallAsync("forget", new { id = _sharedPrefix });

            _harness.Memory.Repository.Stored.Select(m => m.Status).ShouldBe([AIMemoryStatus.Active, AIMemoryStatus.Active]);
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
