// MEM-16 — Memory is cleaned up with what it belongs to (AC1-AC3, AC6-AC8)
using Shouldly;
using Umbraco.AI.Agent.Core.Memory;
using Xunit;

namespace Umbraco.AI.Agent.Tests.Unit.Memory;

// AC1-AC3: UserDeletedMemoryHandler / AgentDeletedMemoryHandler handling the CMS user-deleted and
// AIAgentDeletedNotification. AC6, AC7: AIMemoryService list reads over the repository fake.
//
// Pending specs: each body is the intended arrange/act/assert as comments, so this file compiles
// before the types exist. The builder replaces the comments with code and removes the Skip.
public class MemoryCleanUpTests
{
    #region Happy path

    public class GivenAUserWithOwnLayers
    {
        public GivenAUserWithOwnLayers()
        {
            // User has "user" and "user-agent" memories; the user-deleted notification is handled.
        }

        // AC1
        [Fact(Skip = "Pending")]
        public void UserDeleted_RemovesTheirOwnLayers()
        {
            // When: the repository is read for that user
            // Then: repository.Stored.Where(m => m.SpaceKey == userKey).ShouldBeEmpty();
        }
    }

    public class GivenAUserWhoSavedIntoAProject
    {
        public GivenAUserWhoSavedIntoAProject()
        {
            // User saved a "project" memory; the user-deleted notification is handled.
        }

        // AC2
        [Fact(Skip = "Pending")]
        public void UserDeleted_KeepsTheProjectMemory()
        {
            // When: the repository is read
            // Then: repository.Find(projectMemory.Id).ShouldNotBeNull();
        }
    }

    public class GivenUserAgentMemoriesForAgentA
    {
        public GivenUserAgentMemoriesForAgentA()
        {
            // "user-agent" memories for agent A; AIAgentDeletedNotification for A is handled.
        }

        // AC3
        [Fact(Skip = "Pending")]
        public void AgentDeleted_RemovesItsPrivateMemories()
        {
            // When: the repository is read
            // Then: repository.Stored.Where(m => m.AgentId == agentA).ShouldBeEmpty();
        }
    }

    public class GivenAMemoryWhoseEndDatePassed
    {
        private readonly MemoryServiceHarness _harness = new();
        private readonly AIMemory _expired;

        public GivenAMemoryWhoseEndDatePassed()
            => _expired = _harness.Repository.Seed(_harness.PrivateSpace, expiresAt: DateTime.UtcNow.AddDays(-1));

        // AC6
        [Fact]
        public async Task ListRead_DeletesTheRow()
        {
            await _harness.Service.ListMemoriesAsync(_harness.PrivateSpace, _harness.UserKey);

            _harness.Repository.Find(_expired.Id).ShouldBeNull();
        }
    }

    public class GivenAMemoryReplaced8DaysAgo
    {
        private readonly MemoryServiceHarness _harness = new();
        private readonly AIMemory _replaced;

        public GivenAMemoryReplaced8DaysAgo()
            => _replaced = _harness.Repository.Seed(_harness.PrivateSpace, AIMemoryStatus.Replaced, dateModified: DateTime.UtcNow.AddDays(-8));

        // AC7
        [Fact]
        public async Task ListRead_DeletesTheReplacedRow()
        {
            await _harness.Service.ListMemoriesAsync(_harness.PrivateSpace, _harness.UserKey);

            _harness.Repository.Find(_replaced.Id).ShouldBeNull();
        }
    }

    public class GivenAMemoryReplaced6DaysAgo
    {
        private readonly MemoryServiceHarness _harness = new();
        private readonly AIMemory _replaced;

        public GivenAMemoryReplaced6DaysAgo()
            => _replaced = _harness.Repository.Seed(_harness.PrivateSpace, AIMemoryStatus.Replaced, dateModified: DateTime.UtcNow.AddDays(-6));

        // AC7 (inside the 7 days it stays, for Undo)
        [Fact]
        public async Task ListRead_KeepsTheReplacedRow()
        {
            await _harness.Service.ListMemoriesAsync(_harness.PrivateSpace, _harness.UserKey);

            _harness.Repository.Find(_replaced.Id).ShouldNotBeNull();
        }
    }

    public class GivenAMemoryForgotten8DaysAgo
    {
        private readonly MemoryServiceHarness _harness = new();
        private readonly AIMemory _forgotten;

        public GivenAMemoryForgotten8DaysAgo()
            => _forgotten = _harness.Repository.Seed(_harness.PrivateSpace, AIMemoryStatus.Forgotten, dateModified: DateTime.UtcNow.AddDays(-8));

        // AC8
        [Fact]
        public async Task ListRead_DeletesTheForgottenRow()
        {
            await _harness.Service.ListMemoriesAsync(_harness.PrivateSpace, _harness.UserKey);

            _harness.Repository.Find(_forgotten.Id).ShouldBeNull();
        }
    }

    public class GivenABulkDelete
    {
        private readonly MemoryServiceHarness _harness = new();
        private readonly Guid _otherUser = Guid.NewGuid();

        [Fact]
        public async Task ByUser_DeletesAboutYouAndPrivateMemories()
        {
            _harness.Repository.Seed(_harness.AboutYou);
            _harness.Repository.Seed(_harness.PrivateSpace, AIMemoryStatus.Forgotten);

            await _harness.Service.DeleteMemoriesByUserAsync(_harness.UserKey);

            _harness.Repository.Stored.ShouldBeEmpty();
        }

        [Fact]
        public async Task ByUser_KeepsTheirSharedSpaceMemories()
        {
            var project = _harness.Repository.Seed(new AIMemorySpace("project", Guid.NewGuid()));

            await _harness.Service.DeleteMemoriesByUserAsync(project.CreatedByUserKey);

            _harness.Repository.Find(project.Id).ShouldNotBeNull();
        }

        [Fact]
        public async Task ByUser_KeepsAnotherUsersMemories()
        {
            var other = _harness.Repository.Seed(new AIMemorySpace(AIMemorySpaceTypes.User, _otherUser));

            await _harness.Service.DeleteMemoriesByUserAsync(_harness.UserKey);

            _harness.Repository.Find(other.Id).ShouldNotBeNull();
        }

        [Fact]
        public async Task ByAgent_DeletesItsPrivateMemories()
        {
            _harness.Repository.Seed(_harness.PrivateSpace);

            await _harness.Service.DeleteMemoriesByAgentAsync(_harness.AgentId);

            _harness.Repository.Stored.ShouldBeEmpty();
        }

        [Fact]
        public async Task ByAgent_KeepsAboutYou()
        {
            var aboutYou = _harness.Repository.Seed(_harness.AboutYou);

            await _harness.Service.DeleteMemoriesByAgentAsync(_harness.AgentId);

            _harness.Repository.Find(aboutYou.Id).ShouldNotBeNull();
        }

        [Fact]
        public async Task BySpace_DeletesWhateverStatusItHolds()
        {
            var space = new AIMemorySpace("project", Guid.NewGuid());
            _harness.Repository.Seed(space);
            _harness.Repository.Seed(space, AIMemoryStatus.Held);

            await _harness.Service.DeleteMemoriesBySpaceAsync(space);

            _harness.Repository.Stored.ShouldBeEmpty();
        }

        [Fact]
        public async Task BySpace_KeepsOtherSpaces()
        {
            var other = _harness.Repository.Seed(new AIMemorySpace("project", Guid.NewGuid()));

            await _harness.Service.DeleteMemoriesBySpaceAsync(new AIMemorySpace("project", Guid.NewGuid()));

            _harness.Repository.Find(other.Id).ShouldNotBeNull();
        }
    }

    #endregion
}
