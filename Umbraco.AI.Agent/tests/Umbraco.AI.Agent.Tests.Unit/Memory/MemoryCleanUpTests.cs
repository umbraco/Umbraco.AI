// MEM-16 — Memory is cleaned up with what it belongs to (AC1-AC3, AC6-AC8)
using Moq;
using Shouldly;
using Umbraco.AI.Agent.Core.Agents;
using Umbraco.AI.Agent.Core.Memory;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Notifications;
using Xunit;

namespace Umbraco.AI.Agent.Tests.Unit.Memory;

// AC1-AC3: UserDeletedMemoryHandler / AgentDeletedMemoryHandler handling the CMS user-deleted and
// AIAgentDeletedNotification. AC6, AC7: AIMemoryService list reads over the repository fake.
//
public class MemoryCleanUpTests
{
    private static void DeleteUser(MemoryServiceHarness harness, Guid userKey)
    {
        var user = new Mock<IUser>();
        user.SetupGet(u => u.Key).Returns(userKey);
        var notification = new UserDeletedNotification(user.Object, new EventMessages());
        new UserDeletedMemoryHandler(harness.Service).HandleAsync(notification, CancellationToken.None).GetAwaiter().GetResult();
    }

    #region Happy path

    public class GivenAUserWithOwnLayers
    {
        private readonly MemoryServiceHarness _harness = new();

        public GivenAUserWithOwnLayers()
        {
            _harness.Repository.Seed(_harness.AboutYou);
            _harness.Repository.Seed(_harness.PrivateSpace);
            DeleteUser(_harness, _harness.UserKey);
        }

        // AC1
        [Fact]
        public void UserDeleted_RemovesTheirOwnLayers()
            => _harness.Repository.Stored.Where(m => m.SpaceKey == _harness.UserKey).ShouldBeEmpty();
    }

    public class GivenAUserWhoSavedIntoAProject
    {
        private readonly MemoryServiceHarness _harness = new();
        private readonly AIMemory _projectMemory;

        public GivenAUserWhoSavedIntoAProject()
        {
            _projectMemory = _harness.Repository.Seed(new AIMemorySpace("project", Guid.NewGuid()), createdByUserKey: _harness.UserKey);
            _harness.Repository.Seed(_harness.AboutYou);
            DeleteUser(_harness, _harness.UserKey);
        }

        // AC2
        [Fact]
        public void UserDeleted_KeepsTheProjectMemory()
            => _harness.Repository.Find(_projectMemory.Id).ShouldNotBeNull();
    }

    public class GivenUserAgentMemoriesForAgentA
    {
        private readonly MemoryServiceHarness _harness = new();
        private readonly AIMemory _otherAgent;
        private readonly AIMemory _aboutYou;

        public GivenUserAgentMemoriesForAgentA()
        {
            _harness.Repository.Seed(_harness.PrivateSpace);
            _otherAgent = _harness.Repository.Seed(new AIMemorySpace(AIMemorySpaceTypes.UserAgent, _harness.UserKey, Guid.NewGuid()));
            _aboutYou = _harness.Repository.Seed(_harness.AboutYou);

            var notification = new AIAgentDeletedNotification(_harness.AgentId, new EventMessages());
            new AgentDeletedMemoryHandler(_harness.Service).HandleAsync(notification, CancellationToken.None).GetAwaiter().GetResult();
        }

        // AC3
        [Fact]
        public void AgentDeleted_RemovesItsPrivateMemories()
            => _harness.Repository.Stored.Where(m => m.AgentId == _harness.AgentId).ShouldBeEmpty();

        [Fact]
        public void AgentDeleted_KeepsOtherAgentsAndAboutYou()
        {
            _harness.Repository.Find(_otherAgent.Id).ShouldNotBeNull();
            _harness.Repository.Find(_aboutYou.Id).ShouldNotBeNull();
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
