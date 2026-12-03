// MEM-10 — Hooks around saving and deleting (AC1-AC5)
using Shouldly;
using Umbraco.AI.Agent.Core.Memory;
using Xunit;

namespace Umbraco.AI.Agent.Tests.Unit.Memory;

// AIMemoryService with a mocked IEventAggregator (as AIConversationServiceNotificationTests does).
// The remember tool (T10) and the DELETE controller (T14) call these service methods; AC1 and AC2 are
// the service's answer to a cancelled save, which the tool turns into not_saved.
public class MemoryNotificationsTests
{
    #region Happy path

    public class GivenAHandlerForSaved
    {
        [Fact]
        public async Task Save_PublishesTheSavedMemory()
        {
            var harness = new MemoryServiceHarness();
            var saved = harness.Captured<AIMemorySavedNotification>();

            await harness.Save("Prefers British English");

            saved.Single().Entity.Text.ShouldBe("Prefers British English");
        }
    }

    public class GivenAHandlerForDeleted
    {
        [Fact]
        public async Task Delete_PublishesTheDeletedMemory()
        {
            var harness = new MemoryServiceHarness();
            var memory = harness.Repository.Seed(harness.PrivateSpace);
            var deleted = harness.Captured<AIMemoryDeletedNotification>();

            await harness.Service.DeleteMemoryAsync(memory.Id, harness.UserKey);

            deleted.Single().EntityId.ShouldBe(memory.Id);
        }
    }

    #endregion

    #region Sad path

    public class GivenAHandlerThatCancelsSaving
    {
        private readonly MemoryServiceHarness _harness = new();

        public GivenAHandlerThatCancelsSaving() => _harness.CancelSaving();

        // AC1
        [Fact]
        public async Task Save_IsCancelled()
            => (await _harness.Save("Prefers British English")).Status.ShouldBe(AIMemoryOperationStatus.Cancelled);

        // AC2
        [Fact]
        public async Task Save_StoresNothing()
        {
            await _harness.Save("Prefers British English");

            _harness.Repository.Stored.ShouldBeEmpty();
        }

        [Fact]
        public async Task Edit_LeavesTheTextAsItWas()
        {
            var memory = _harness.Repository.Seed(_harness.PrivateSpace, text: "old");

            await _harness.Service.UpdateMemoryAsync(memory.Id, "new", null, _harness.UserKey);

            _harness.Repository.Find(memory.Id)!.Text.ShouldBe("old");
        }
    }

    public class GivenAHandlerThatCancelsDeleting
    {
        private readonly MemoryServiceHarness _harness = new();
        private readonly AIMemory _memory;

        public GivenAHandlerThatCancelsDeleting()
        {
            _memory = _harness.Repository.Seed(_harness.PrivateSpace);
            _harness.CancelDeleting();
        }

        // AC4
        [Fact]
        public async Task Delete_KeepsTheMemoryStored()
        {
            await _harness.Service.DeleteMemoryAsync(_memory.Id, _harness.UserKey);

            _harness.Repository.Find(_memory.Id).ShouldNotBeNull();
        }

        [Fact]
        public async Task Delete_IsCancelled()
            => (await _harness.Service.DeleteMemoryAsync(_memory.Id, _harness.UserKey)).Status.ShouldBe(AIMemoryOperationStatus.Cancelled);
    }

    #endregion
}
