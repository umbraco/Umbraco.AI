// MEM-23 — Moving a memory follows the save rules (AC1-AC7)
using Shouldly;
using Umbraco.AI.Agent.Core.Agents;
using Umbraco.AI.Agent.Core.Memory;
using Xunit;

namespace Umbraco.AI.Agent.Tests.Unit.Memory;

// Real entry point: AIMemoryService.MoveMemoryAsync, which the move controller (T14) calls, over the real
// service and an in-memory IAIMemoryRepository fake. The controller maps the status to 200 or 400.
public class MoveMemoryTests
{
    private static Task<Umbraco.Cms.Core.Attempt<AIMemory?, AIMemoryOperationStatus>> MoveToAboutYou(
        MemoryServiceHarness harness,
        AIMemory memory,
        AIAgentMemoryMode mode = AIAgentMemoryMode.WorkAndPerson)
        => harness.Service.MoveMemoryAsync(memory.Id, harness.AboutYou, mode, harness.UserKey);

    #region Happy path

    public class GivenASpaceMemoryAndAnAgentSetToWorkAndPerson
    {
        private readonly MemoryServiceHarness _harness = new();
        private readonly AIMemory _memory;
        private readonly Task<Umbraco.Cms.Core.Attempt<AIMemory?, AIMemoryOperationStatus>> _move;

        public GivenASpaceMemoryAndAnAgentSetToWorkAndPerson()
        {
            _memory = _harness.Repository.Seed(_harness.PrivateSpace);
            _move = MoveToAboutYou(_harness, _memory);
        }

        // AC1
        [Fact]
        public async Task Move_ToAboutYou_Succeeds()
            => (await _move).Status.ShouldBe(AIMemoryOperationStatus.Success);

        // AC1
        [Fact]
        public async Task Move_ToAboutYou_PutsTheMemoryInAboutYou()
        {
            await _move;

            _harness.Repository.Find(_memory.Id)!.SpaceType.ShouldBe(AIMemorySpaceTypes.User);
        }

        // AC1
        [Fact]
        public async Task Move_ToAboutYou_ClearsTheAgentId()
        {
            await _move;

            _harness.Repository.Find(_memory.Id)!.AgentId.ShouldBeNull();
        }

        [Fact]
        public async Task Move_KeepsDateCreated()
        {
            await _move;

            _harness.Repository.Find(_memory.Id)!.DateCreated.ShouldBe(_memory.DateCreated);
        }
    }

    #endregion

    #region Sad path

    public class GivenALessonInASpace
    {
        private readonly MemoryServiceHarness _harness = new();

        // AC2
        [Fact]
        public async Task MoveToAboutYou_IsRefusedWithAReason()
        {
            var lesson = _harness.Repository.Seed(_harness.PrivateSpace, kind: AIMemoryKind.Lesson);

            (await MoveToAboutYou(_harness, lesson)).Status.ShouldBe(AIMemoryOperationStatus.LessonInAboutYou);
        }
    }

    public class GivenThePersonalSwitchIsOff
    {
        private readonly MemoryServiceHarness _harness = new() { PersonalSwitchOn = false };

        // AC3
        [Fact]
        public async Task MoveToAboutYou_IsRefusedWithAReason()
        {
            var memory = _harness.Repository.Seed(_harness.PrivateSpace);

            (await MoveToAboutYou(_harness, memory)).Status.ShouldBe(AIMemoryOperationStatus.AboutYouNotAllowed);
        }
    }

    public class GivenPersonalMemoryNotAllowed
    {
        private readonly MemoryServiceHarness _harness = new() { Policy = AIPersonalMemoryPolicy.NotAllowed };

        // AC4
        [Fact]
        public async Task MoveToAboutYou_IsRefusedWithAReason()
        {
            var memory = _harness.Repository.Seed(_harness.PrivateSpace);

            (await MoveToAboutYou(_harness, memory)).Status.ShouldBe(AIMemoryOperationStatus.AboutYouNotAllowed);
        }
    }

    public class GivenAnAgentSetToWork
    {
        private readonly MemoryServiceHarness _harness = new();

        // R22b: the agent's mode doesn't allow "about you"
        [Fact]
        public async Task MoveToAboutYou_IsRefusedWithAReason()
        {
            var memory = _harness.Repository.Seed(_harness.PrivateSpace);

            (await MoveToAboutYou(_harness, memory, AIAgentMemoryMode.Work)).Status.ShouldBe(AIMemoryOperationStatus.AboutYouNotAllowed);
        }
    }

    public class GivenAnAgentWithMemoryOff
    {
        private readonly MemoryServiceHarness _harness = new();

        [Fact]
        public async Task MoveToItsPrivateSpace_IsRefused()
        {
            var memory = _harness.Repository.Seed(_harness.PrivateSpace);

            var result = await _harness.Service.MoveMemoryAsync(memory.Id, _harness.PrivateSpace, AIAgentMemoryMode.Off, _harness.UserKey);

            result.Status.ShouldBe(AIMemoryOperationStatus.AgentMemoryOff);
        }
    }

    public class GivenAHeldMemory
    {
        private readonly MemoryServiceHarness _harness = new();

        // AC5
        [Fact]
        public async Task Move_IsRefusedWithKeepItFirst()
        {
            var held = _harness.Repository.Seed(_harness.PrivateSpace, AIMemoryStatus.Held);

            (await MoveToAboutYou(_harness, held)).Status.ShouldBe(AIMemoryOperationStatus.MemoryHeld);
        }
    }

    public class GivenAboutYouHolding30ActiveMemories
    {
        private readonly MemoryServiceHarness _harness = new();
        private readonly AIMemory _memory;

        public GivenAboutYouHolding30ActiveMemories()
        {
            _harness.Repository.SeedMany(_harness.AboutYou, 30);
            _memory = _harness.Repository.Seed(_harness.PrivateSpace);
        }

        // AC6
        [Fact]
        public async Task Move_IsRefusedWithMemoryIsFull()
            => (await MoveToAboutYou(_harness, _memory)).Status.ShouldBe(AIMemoryOperationStatus.Full);

        // AC6
        [Fact]
        public async Task Move_LeavesTheMemoryWhereItWas()
        {
            await MoveToAboutYou(_harness, _memory);

            _harness.Repository.Find(_memory.Id)!.SpaceType.ShouldBe(AIMemorySpaceTypes.UserAgent);
        }
    }

    public class GivenAMergedMemoryMovedToAboutYou
    {
        private readonly MemoryServiceHarness _harness = new();
        private readonly AIMemory _a;
        private readonly AIMemory _b;
        private readonly AIMemory _merged;

        public GivenAMergedMemoryMovedToAboutYou()
        {
            _a = _harness.Repository.Seed(_harness.PrivateSpace);
            _b = _harness.Repository.Seed(_harness.PrivateSpace);
            _merged = _harness.Save("merged", replaces: [_a.Id, _b.Id]).GetAwaiter().GetResult().Result!;
            MoveToAboutYou(_harness, _merged).GetAwaiter().GetResult();
        }

        // AC7
        [Fact]
        public async Task DeleteM_LeavesABothReplaced()
        {
            await _harness.Service.DeleteMemoryAsync(_merged.Id, _harness.UserKey);

            _harness.Repository.Find(_a.Id)!.Status.ShouldBe(AIMemoryStatus.Replaced);
        }

        // AC7
        [Fact]
        public async Task DeleteM_LeavesBBothReplaced()
        {
            await _harness.Service.DeleteMemoryAsync(_merged.Id, _harness.UserKey);

            _harness.Repository.Find(_b.Id)!.Status.ShouldBe(AIMemoryStatus.Replaced);
        }
    }

    public class GivenAMergedMemoryMovedAwayAndBack
    {
        private readonly MemoryServiceHarness _harness = new();
        private readonly AIMemory _a;

        public GivenAMergedMemoryMovedAwayAndBack()
        {
            _a = _harness.Repository.Seed(_harness.PrivateSpace);
            var merged = _harness.Save("merged", replaces: _a.Id).GetAwaiter().GetResult().Result!;
            MoveToAboutYou(_harness, merged).GetAwaiter().GetResult();
            _harness.Service.MoveMemoryAsync(merged.Id, _harness.PrivateSpace, AIAgentMemoryMode.WorkAndPerson, _harness.UserKey).GetAwaiter().GetResult();
            _harness.Service.DeleteMemoryAsync(merged.Id, _harness.UserKey).GetAwaiter().GetResult();
        }

        // R22b: the links went with the first move, so coming back doesn't revive them
        [Fact]
        public void Delete_LeavesTheOriginalReplaced()
            => _harness.Repository.Find(_a.Id)!.Status.ShouldBe(AIMemoryStatus.Replaced);
    }

    public class GivenATargetThatIsNotWellFormed
    {
        private readonly MemoryServiceHarness _harness = new();

        [Fact]
        public async Task AboutYouWithAnAgent_IsRefused()
        {
            var memory = _harness.Repository.Seed(_harness.PrivateSpace);
            var target = new Core.Memory.AIMemorySpace(AIMemorySpaceTypes.User, _harness.UserKey, _harness.AgentId);

            (await _harness.Service.MoveMemoryAsync(memory.Id, target, AIAgentMemoryMode.WorkAndPerson, _harness.UserKey))
                .Status.ShouldBe(AIMemoryOperationStatus.InvalidSpace);
        }

        [Fact]
        public async Task PrivateSpaceWithoutAnAgent_IsRefused()
        {
            var memory = _harness.Repository.Seed(_harness.AboutYou);
            var target = new Core.Memory.AIMemorySpace(AIMemorySpaceTypes.UserAgent, _harness.UserKey);

            (await _harness.Service.MoveMemoryAsync(memory.Id, target, AIAgentMemoryMode.WorkAndPerson, _harness.UserKey))
                .Status.ShouldBe(AIMemoryOperationStatus.InvalidSpace);
        }
    }

    #endregion
}
