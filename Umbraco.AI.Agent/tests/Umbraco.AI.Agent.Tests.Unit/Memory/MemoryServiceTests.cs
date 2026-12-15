using Shouldly;
using Umbraco.AI.Agent.Core.Memory;
using Xunit;

namespace Umbraco.AI.Agent.Tests.Unit.Memory;

// AIMemoryService rules that no single story owns: reading in any status, editing, access.
public class MemoryServiceTests
{
    public class GivenAMemoryThatIsEdited
    {
        private readonly MemoryServiceHarness _harness = new();
        private readonly AIMemory _before;

        public GivenAMemoryThatIsEdited()
        {
            _before = _harness.Repository.Seed(_harness.PrivateSpace, dateModified: DateTime.UtcNow.AddDays(-3));
            _harness.Service.UpdateMemoryAsync(_before.Id, "  new text ", new DateTime(2099, 3, 1, 0, 0, 0, DateTimeKind.Utc), _harness.UserKey)
                .GetAwaiter().GetResult();
        }

        [Fact]
        public void Text_IsTheNewTrimmedText() => _harness.Repository.Find(_before.Id)!.Text.ShouldBe("new text");

        [Fact]
        public void EndDate_IsSet() => _harness.Repository.Find(_before.Id)!.ExpiresAt!.Value.Year.ShouldBe(2099);

        [Fact]
        public void DateCreated_IsKept() => _harness.Repository.Find(_before.Id)!.DateCreated.ShouldBe(_before.DateCreated);

        [Fact]
        public void SpaceType_IsKept() => _harness.Repository.Find(_before.Id)!.SpaceType.ShouldBe(_before.SpaceType);

        [Fact]
        public void SpaceKey_IsKept() => _harness.Repository.Find(_before.Id)!.SpaceKey.ShouldBe(_before.SpaceKey);

        [Fact]
        public void DateModified_Moves() => _harness.Repository.Find(_before.Id)!.DateModified.ShouldBeGreaterThan(_before.DateModified);

        [Fact]
        public async Task Edit_WithEmptyText_IsRefused()
            => (await _harness.Service.UpdateMemoryAsync(_before.Id, " ", null, _harness.UserKey)).Status.ShouldBe(AIMemoryOperationStatus.EmptyText);

        [Fact]
        public async Task Edit_WithTooLongText_IsRefused()
            => (await _harness.Service.UpdateMemoryAsync(_before.Id, new string('a', 301), null, _harness.UserKey)).Status.ShouldBe(AIMemoryOperationStatus.TextTooLong);

        [Fact]
        public async Task Edit_ByAnotherUser_IsNotFound()
            => (await _harness.Service.UpdateMemoryAsync(_before.Id, "x", null, Guid.NewGuid())).Status.ShouldBe(AIMemoryOperationStatus.NotFound);
    }

    public class GivenAnEditThatLooksLikeASecret
    {
        private readonly MemoryServiceHarness _harness = new();
        private readonly AIMemory _before;
        private readonly Umbraco.Cms.Core.Attempt<AIMemory?, AIMemoryOperationStatus> _result;

        public GivenAnEditThatLooksLikeASecret()
        {
            _before = _harness.Repository.Seed(_harness.PrivateSpace, text: "old text");
            _result = _harness.Service.UpdateMemoryAsync(_before.Id, "sk-" + new string('a', 40), null, _harness.UserKey)
                .GetAwaiter().GetResult();
        }

        [Fact]
        public void Edit_IsRefusedAsASecret() => _result.Status.ShouldBe(AIMemoryOperationStatus.SecretRefused);

        [Fact]
        public void Edit_KeepsTheOldText() => _harness.Repository.Find(_before.Id)!.Text.ShouldBe("old text");
    }

    public class GivenAnEditAnotherCheckRefuses
    {
        private readonly MemoryServiceHarness _harness = new();

        [Fact]
        public async Task Edit_IsRefusedAndNotSaved()
        {
            _harness.AddSaveCheck(new FixedSaveCheck(AIMemorySaveCheckResult.NotSaved(AIMemoryHoldReasons.InstructionLike)));
            var before = _harness.Repository.Seed(_harness.PrivateSpace, text: "old text");

            var result = await _harness.Service.UpdateMemoryAsync(before.Id, "fine text", null, _harness.UserKey);

            (result.Status, _harness.Repository.Find(before.Id)!.Text).ShouldBe((AIMemoryOperationStatus.SaveRefused, "old text"));
        }
    }

    public class GivenMemoriesInEveryStatus
    {
        private readonly MemoryServiceHarness _harness = new();

        [Theory]
        [InlineData(AIMemoryStatus.Active)]
        [InlineData(AIMemoryStatus.Held)]
        [InlineData(AIMemoryStatus.Replaced)]
        [InlineData(AIMemoryStatus.Forgotten)]
        public async Task Get_ReturnsItWithinItsSevenDays(AIMemoryStatus status)
        {
            var memory = _harness.Repository.Seed(_harness.PrivateSpace, status, dateModified: DateTime.UtcNow.AddDays(-6));

            (await _harness.Service.GetMemoryAsync(memory.Id, _harness.UserKey)).Result!.Status.ShouldBe(status);
        }

        [Fact]
        public async Task Get_OfAnExpiredMemory_IsNotFound()
        {
            var memory = _harness.Repository.Seed(_harness.PrivateSpace, expiresAt: DateTime.UtcNow.AddMinutes(-1));

            (await _harness.Service.GetMemoryAsync(memory.Id, _harness.UserKey)).Status.ShouldBe(AIMemoryOperationStatus.NotFound);
        }

        [Fact]
        public async Task List_LeavesReplacedAndForgottenOut()
        {
            _harness.Repository.Seed(_harness.PrivateSpace, AIMemoryStatus.Replaced);
            _harness.Repository.Seed(_harness.PrivateSpace, AIMemoryStatus.Forgotten);

            (await _harness.Service.ListMemoriesAsync(_harness.PrivateSpace, _harness.UserKey)).Result!.ShouldBeEmpty();
        }

        [Fact]
        public async Task Keep_OfAnActiveMemory_IsNotFound()
        {
            var memory = _harness.Repository.Seed(_harness.PrivateSpace);

            (await _harness.Service.KeepMemoryAsync(memory.Id, _harness.UserKey)).Status.ShouldBe(AIMemoryOperationStatus.NotFound);
        }

        [Fact]
        public async Task Forget_ByAnotherUser_IsNotFound()
        {
            var memory = _harness.Repository.Seed(_harness.PrivateSpace);

            (await _harness.Service.ForgetMemoryAsync(memory.Id, Guid.NewGuid())).Status.ShouldBe(AIMemoryOperationStatus.NotFound);
        }
    }

    public class GivenAFullSpaceWithExpiredMemories
    {
        private readonly MemoryServiceHarness _harness = new();

        // R25: expired rows are cleared when their layer needs room
        [Fact]
        public async Task Save_Succeeds()
        {
            _harness.Repository.SeedMany(_harness.PrivateSpace, 49);
            _harness.Repository.Seed(_harness.PrivateSpace, expiresAt: DateTime.UtcNow.AddDays(-1));
            _harness.Repository.Seed(_harness.PrivateSpace, AIMemoryStatus.Forgotten, dateModified: DateTime.UtcNow.AddDays(-9));

            (await _harness.Save("new")).Status.ShouldBe(AIMemoryOperationStatus.Success);
        }
    }

    public class GivenALessonSavedToASpace
    {
        [Fact]
        public async Task Save_StoresKindLesson()
        {
            var harness = new MemoryServiceHarness();

            var saved = await harness.Save("lead with the material", kind: AIMemoryKind.Lesson);

            harness.Repository.Find(saved.Result!.Id)!.Kind.ShouldBe(AIMemoryKind.Lesson);
        }
    }

    public class GivenTwoHeldSavesReplacingTheSameOriginal
    {
        private readonly MemoryServiceHarness _harness = new();
        private readonly AIMemory _a;
        private readonly AIMemory _firstHeld;
        private readonly Umbraco.Cms.Core.Attempt<AIMemory?, AIMemoryOperationStatus> _second;

        public GivenTwoHeldSavesReplacingTheSameOriginal()
        {
            _a = _harness.Repository.Seed(_harness.PrivateSpace);
            _firstHeld = _harness.Save("first", holdReason: AIMemoryHoldReasons.EchoesContent, replaces: _a.Id).GetAwaiter().GetResult().Result!;
            _second = _harness.Save("second", holdReason: AIMemoryHoldReasons.EchoesContent, replaces: _a.Id).GetAwaiter().GetResult();
        }

        [Fact]
        public void TheSecondSave_IsRefused() => _second.Status.ShouldBe(AIMemoryOperationStatus.InvalidReplaces);

        // MEM-06 AC8: keeping the first still retires the original
        [Fact]
        public async Task KeepingTheFirst_StillRetiresTheOriginal()
        {
            await _harness.Service.KeepMemoryAsync(_firstHeld.Id, _harness.UserKey);

            _harness.Repository.Find(_a.Id)!.Status.ShouldBe(AIMemoryStatus.Replaced);
        }
    }

    public class GivenAnOriginalWaitingUnderAHeldMemoryThatExpired
    {
        private readonly MemoryServiceHarness _harness = new();

        // The held memory is purged on read, so the link to it must not be left behind.
        [Fact]
        public async Task List_ClearsTheDanglingLink()
        {
            var held = _harness.Repository.Seed(_harness.PrivateSpace, AIMemoryStatus.Held, dateModified: DateTime.UtcNow.AddDays(-8));
            var a = _harness.Repository.Seed(_harness.PrivateSpace, replacedById: held.Id);

            await _harness.Service.ListMemoriesAsync(_harness.PrivateSpace, _harness.UserKey);

            _harness.Repository.Find(a.Id)!.ReplacedById.ShouldBeNull();
        }

        [Fact]
        public async Task Move_ClearsTheLinkToTheHeldMemory()
        {
            var held = _harness.Repository.Seed(_harness.PrivateSpace, AIMemoryStatus.Held);
            var a = _harness.Repository.Seed(_harness.PrivateSpace, replacedById: held.Id);

            await _harness.Service.MoveMemoryAsync(a.Id, _harness.AboutYou, Core.Agents.AIAgentMemoryMode.WorkAndPerson, _harness.UserKey);

            _harness.Repository.Find(a.Id)!.ReplacedById.ShouldBeNull();
        }
    }

    public class GivenAnExpiredHeldMemoryPurgedByAGet
    {
        private readonly MemoryServiceHarness _harness = new();
        private readonly AIMemory _original;
        private readonly AIMemory _held;

        public GivenAnExpiredHeldMemoryPurgedByAGet()
        {
            _held = _harness.Repository.Seed(_harness.PrivateSpace, AIMemoryStatus.Held, dateModified: DateTime.UtcNow.AddDays(-8));
            _original = _harness.Repository.Seed(_harness.PrivateSpace, replacedById: _held.Id);
            _harness.Service.GetMemoryAsync(_held.Id, _harness.UserKey).GetAwaiter().GetResult();
        }

        [Fact]
        public void TheHeldMemory_IsDeleted() => _harness.Repository.Find(_held.Id).ShouldBeNull();

        [Fact]
        public async Task ASaveReplacingTheOriginal_Succeeds()
            => (await _harness.Save("merged", replaces: _original.Id)).Status.ShouldBe(AIMemoryOperationStatus.Success);
    }

    public class GivenAForgottenMemoryThatReplacedAnOriginal
    {
        // Undo only brings originals back for an active memory.
        [Fact]
        public async Task Delete_LeavesTheOriginalReplaced()
        {
            var harness = new MemoryServiceHarness();
            var forgotten = harness.Repository.Seed(harness.PrivateSpace, AIMemoryStatus.Forgotten);
            var original = harness.Repository.Seed(harness.PrivateSpace, AIMemoryStatus.Replaced, replacedById: forgotten.Id);

            await harness.Service.DeleteMemoryAsync(forgotten.Id, harness.UserKey);

            harness.Repository.Find(original.Id)!.Status.ShouldBe(AIMemoryStatus.Replaced);
        }
    }
}
