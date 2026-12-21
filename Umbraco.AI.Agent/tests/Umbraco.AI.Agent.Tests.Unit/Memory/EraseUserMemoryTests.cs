// MEM-24 — An admin erases a user's AI data (AC2, AC3)
using Shouldly;

using Umbraco.AI.Agent.Core.Memory;
using Umbraco.AI.Core.UserData;
using Umbraco.Cms.Core.Events;

using Xunit;

namespace Umbraco.AI.Agent.Tests.Unit.Memory;

// Real entry point: UserDataErasingMemoryHandler handling AIUserDataErasingNotification (published by
// core's erase endpoint) over the real AIMemoryService and an in-memory IAIMemoryRepository fake.
// The endpoint, dialog and toast (AC1, AC4-AC12) belong to core and its own specs.
public class EraseUserMemoryTests
{
    private static void EraseUser(MemoryServiceHarness harness, Guid userKey)
    {
        var notification = new AIUserDataErasingNotification(userKey, new EventMessages());
        new UserDataErasingMemoryHandler(harness.Service).HandleAsync(notification, CancellationToken.None).GetAwaiter().GetResult();
    }

    #region Happy path

    public class GivenSophieWithMemoriesOfEveryKind
    {
        private readonly MemoryServiceHarness _harness = new();

        public GivenSophieWithMemoriesOfEveryKind()
        {
            _harness.Repository.Seed(_harness.AboutYou);
            _harness.Repository.Seed(_harness.AboutYou, AIMemoryStatus.Held);
            _harness.Repository.Seed(_harness.PrivateSpace);
            _harness.Repository.Seed(_harness.PrivateSpace, AIMemoryStatus.Forgotten);
            EraseUser(_harness, _harness.UserKey);
        }

        // AC2
        [Fact]
        public void Erase_LeavesNoneOfHerOwnRows()
            => _harness.Repository.Stored.Where(m => m.SpaceKey == _harness.UserKey).ShouldBeEmpty();
    }

    #endregion

    #region Sad path

    public class GivenSophieSavedAMemoryInAProject
    {
        private readonly MemoryServiceHarness _harness = new();
        private readonly AIMemory _projectMemory;

        public GivenSophieSavedAMemoryInAProject()
        {
            _projectMemory = _harness.Repository.Seed(new AIMemorySpace("project", Guid.NewGuid()), createdByUserKey: _harness.UserKey);
            _harness.Repository.Seed(_harness.AboutYou);
            EraseUser(_harness, _harness.UserKey);
        }

        // AC3
        [Fact]
        public void Erase_LeavesTheProjectMemory()
            => _harness.Repository.Find(_projectMemory.Id).ShouldNotBeNull();

        // AC3
        [Fact]
        public void Erase_KeepsTheProjectMemoryCreditedToHer()
            => _harness.Repository.Find(_projectMemory.Id)!.CreatedByUserKey.ShouldBe(_harness.UserKey);
    }

    #endregion
}
