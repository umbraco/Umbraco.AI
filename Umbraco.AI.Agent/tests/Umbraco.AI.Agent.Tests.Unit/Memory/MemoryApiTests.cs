// MEM-23 (AC1-AC7 through POST /{id}/move), MEM-07 (AC8, AC9 through POST /{id}/restore),
// MEM-15 (AC6, AC7 through the shared-space routes), MEM-09 (AC3-AC6 through the routes), MEM-12 (AC3, AC4)
using Microsoft.AspNetCore.Mvc;
using Shouldly;
using Umbraco.AI.Agent.Core.Agents;
using Umbraco.AI.Agent.Core.Memory;
using Umbraco.AI.Agent.Web.Api.Management.Memory.Models;
using Xunit;

namespace Umbraco.AI.Agent.Tests.Unit.Memory;

// The controllers map a service status to a status code and supply what the service needs (the acting
// user, the agent's mode). The rules themselves are covered by the service's own specs.
public class MemoryApiTests
{
    private static MoveMemoryRequestModel ToAboutYou(MemoryApiHarness harness, Guid? agentId = null)
        => new() { SpaceType = AIMemorySpaceTypes.User, SpaceKey = harness.UserKey, AgentId = agentId };

    // A space type only a test resolver owns, with fixed access.
    private sealed class SharedSpaceResolver(bool canRead, bool canWrite) : IAIMemorySpaceResolver
    {
        public IReadOnlyCollection<string> SpaceTypes { get; } = ["conversation"];

        public Task<AIMemorySpace?> ResolveSpaceAsync(AIMemorySpaceRunContext context, CancellationToken cancellationToken = default)
            => Task.FromResult<AIMemorySpace?>(null);

        public Task<bool> CanReadSpaceAsync(AIMemorySpace space, Guid userKey, CancellationToken cancellationToken = default)
            => Task.FromResult(canRead);

        public Task<bool> CanWriteSpaceAsync(AIMemorySpace space, Guid userKey, CancellationToken cancellationToken = default)
            => Task.FromResult(canWrite);
    }

    #region Move

    public class GivenASpaceMemoryAndAnAgentSetToWorkAndPerson
    {
        private readonly MemoryApiHarness _harness = new();
        private readonly AIMemory _memory;
        private readonly IActionResult _result;

        public GivenASpaceMemoryAndAnAgentSetToWorkAndPerson()
        {
            var agent = _harness.AddAgent("Agent A");
            _memory = _harness.Repository.Seed(_harness.PrivateSpace(agent));
            _result = _harness.Move().MoveMemory(_memory.Id, ToAboutYou(_harness)).GetAwaiter().GetResult();
        }

        // MEM-23 AC1
        [Fact]
        public void Move_ReturnsTheMovedMemory()
            => _result.ShouldBeOfType<OkObjectResult>().Value.ShouldBeOfType<MemoryResponseModel>().SpaceType.ShouldBe(AIMemorySpaceTypes.User);

        [Fact]
        public void Move_PutsItInAboutYouWithNoAgent()
        {
            var stored = _harness.Repository.Find(_memory.Id)!;

            (stored.SpaceType, stored.AgentId).ShouldBe((AIMemorySpaceTypes.User, (Guid?)null));
        }

        [Fact]
        public void Move_KeepsDateCreated() => _harness.Repository.Find(_memory.Id)!.DateCreated.ShouldBe(_memory.DateCreated);
    }

    // The mode that rules "about you" in or out is the agent's, which only the API knows.
    public class GivenAMemoryOfAnAgentSetToWork
    {
        private readonly MemoryApiHarness _harness = new();
        private readonly AIMemory _memory;

        public GivenAMemoryOfAnAgentSetToWork()
        {
            var agent = _harness.AddAgent("Work agent", AIAgentMemoryMode.Work);
            _memory = _harness.Repository.Seed(_harness.PrivateSpace(agent));
        }

        [Fact]
        public async Task MoveToAboutYou_ReturnsBadRequest()
            => (await _harness.Move().MoveMemory(_memory.Id, ToAboutYou(_harness))).ShouldBeOfType<BadRequestObjectResult>();

        [Fact]
        public async Task MoveToAboutYou_LeavesItWhereItWas()
        {
            await _harness.Move().MoveMemory(_memory.Id, ToAboutYou(_harness));

            _harness.Repository.Find(_memory.Id)!.SpaceType.ShouldBe(AIMemorySpaceTypes.UserAgent);
        }
    }

    public class GivenAMemoryMovingToAnAgentWithMemoryOff
    {
        private readonly MemoryApiHarness _harness = new();
        private readonly AIMemory _memory;
        private readonly IActionResult _result;

        public GivenAMemoryMovingToAnAgentWithMemoryOff()
        {
            var source = _harness.AddAgent("Source agent");
            var off = _harness.AddAgent("Quiet agent", AIAgentMemoryMode.Off);
            _memory = _harness.Repository.Seed(_harness.PrivateSpace(source));
            _result = _harness.Move().MoveMemory(
                _memory.Id,
                new MoveMemoryRequestModel { SpaceType = AIMemorySpaceTypes.UserAgent, SpaceKey = _harness.UserKey, AgentId = off.Id })
                .GetAwaiter().GetResult();
        }

        [Fact]
        public void Move_ReturnsBadRequestWithTheOffStatus()
            => _result.ShouldBeOfType<BadRequestObjectResult>().Value.ShouldBeOfType<ProblemDetails>()
                .Extensions["operationStatus"].ShouldBe("AgentMemoryOff");

        [Fact]
        public void Move_LeavesItWhereItWas() => _harness.Repository.Find(_memory.Id)!.AgentId.ShouldBe(_memory.AgentId);
    }

    public class GivenAMemoryWithNoAgentAndNoAgentInTheRequest
    {
        private readonly MemoryApiHarness _harness = new(new SharedSpaceResolver(canRead: true, canWrite: true));
        private readonly AIMemory _memory;

        public GivenAMemoryWithNoAgentAndNoAgentInTheRequest()
            => _memory = _harness.Repository.Seed(new AIMemorySpace("conversation", Guid.NewGuid()));

        // No agent means no mode to allow "about you", so the API says so instead of guessing.
        [Fact]
        public async Task MoveToAboutYou_ReturnsBadRequestSayingAnAgentIsNeeded()
            => (await _harness.Move().MoveMemory(_memory.Id, ToAboutYou(_harness))).ShouldBeOfType<BadRequestObjectResult>()
                .Value.ShouldBeOfType<ProblemDetails>().Title.ShouldBe("Agent required");

        [Fact]
        public async Task MoveToAboutYou_LeavesItWhereItWas()
        {
            await _harness.Move().MoveMemory(_memory.Id, ToAboutYou(_harness));

            _harness.Repository.Find(_memory.Id)!.SpaceType.ShouldBe("conversation");
        }
    }

    // MEM-23 AC3, AC4
    public class GivenAboutYouIsSwitchedOffOrNotAllowed
    {
        [Fact]
        public async Task SwitchedOffByTheUser_ReturnsBadRequest()
        {
            var harness = new MemoryApiHarness { Policy = AIPersonalMemoryPolicy.OptIn };
            var memory = harness.Repository.Seed(harness.PrivateSpace(harness.AddAgent("Agent A")));

            (await harness.Move().MoveMemory(memory.Id, ToAboutYou(harness))).ShouldBeOfType<BadRequestObjectResult>();
        }

        [Fact]
        public async Task NotAllowedBySite_ReturnsBadRequest()
        {
            var harness = new MemoryApiHarness { Policy = AIPersonalMemoryPolicy.NotAllowed };
            var memory = harness.Repository.Seed(harness.PrivateSpace(harness.AddAgent("Agent A")));

            (await harness.Move().MoveMemory(memory.Id, ToAboutYou(harness))).ShouldBeOfType<BadRequestObjectResult>();
        }
    }

    // MEM-23 AC2, AC5
    public class GivenALessonOrAHeldMemory
    {
        private readonly MemoryApiHarness _harness = new();
        private readonly AIAgent _agent;

        public GivenALessonOrAHeldMemory() => _agent = _harness.AddAgent("Agent A");

        [Fact]
        public async Task MoveALessonToAboutYou_ReturnsBadRequest()
        {
            var lesson = _harness.Repository.Seed(_harness.PrivateSpace(_agent), kind: AIMemoryKind.Lesson);

            (await _harness.Move().MoveMemory(lesson.Id, ToAboutYou(_harness))).ShouldBeOfType<BadRequestObjectResult>();
        }

        [Fact]
        public async Task MoveAHeldMemory_ReturnsBadRequest()
        {
            var held = _harness.Repository.Seed(_harness.PrivateSpace(_agent), AIMemoryStatus.Held);

            (await _harness.Move().MoveMemory(held.Id, ToAboutYou(_harness))).ShouldBeOfType<BadRequestObjectResult>();
        }
    }

    // MEM-23 AC6
    public class GivenAboutYouHolding30ActiveMemories
    {
        [Fact]
        public async Task Move_ReturnsBadRequest()
        {
            var harness = new MemoryApiHarness();
            harness.Repository.SeedMany(harness.AboutYou, 30);
            var memory = harness.Repository.Seed(harness.PrivateSpace(harness.AddAgent("Agent A")));

            (await harness.Move().MoveMemory(memory.Id, ToAboutYou(harness))).ShouldBeOfType<BadRequestObjectResult>();
        }
    }

    public class GivenAMoveToAnotherUsersSpace
    {
        [Fact]
        public async Task Move_ReturnsNotFound()
        {
            var harness = new MemoryApiHarness();
            var memory = harness.Repository.Seed(harness.PrivateSpace(harness.AddAgent("Agent A")));
            var target = new MoveMemoryRequestModel { SpaceType = AIMemorySpaceTypes.User, SpaceKey = Guid.NewGuid() };

            (await harness.Move().MoveMemory(memory.Id, target)).ShouldBeOfType<NotFoundObjectResult>();
        }
    }

    #endregion

    #region Keep, restore, forget notes

    // MEM-07 AC8
    public class GivenAForgottenMemory
    {
        private readonly MemoryApiHarness _harness = new();
        private readonly AIMemory _memory;
        private readonly IActionResult _result;

        public GivenAForgottenMemory()
        {
            _memory = _harness.Repository.Seed(_harness.AboutYou, AIMemoryStatus.Forgotten, dateModified: DateTime.UtcNow.AddDays(-2));
            _result = _harness.Restore().RestoreMemory(_memory.Id).GetAwaiter().GetResult();
        }

        [Fact]
        public void Restore_ReturnsTheActiveMemory()
            => _result.ShouldBeOfType<OkObjectResult>().Value.ShouldBeOfType<MemoryResponseModel>().Status.ShouldBe("active");

        [Fact]
        public async Task GetById_StillFindsAForgottenMemoryInsideItsSevenDays()
        {
            var forgotten = _harness.Repository.Seed(_harness.AboutYou, AIMemoryStatus.Forgotten);

            (await _harness.ById().GetMemoryById(forgotten.Id)).ShouldBeOfType<OkObjectResult>()
                .Value.ShouldBeOfType<MemoryResponseModel>().Status.ShouldBe("forgotten");
        }
    }

    // MEM-07 AC9
    public class GivenAForgottenMemoryAndAFullLayer
    {
        private readonly MemoryApiHarness _harness = new();
        private readonly AIMemory _memory;

        public GivenAForgottenMemoryAndAFullLayer()
        {
            _memory = _harness.Repository.Seed(_harness.AboutYou, AIMemoryStatus.Forgotten);
            _harness.Repository.SeedMany(_harness.AboutYou, 30);
        }

        [Fact]
        public async Task Restore_ReturnsBadRequest()
            => (await _harness.Restore().RestoreMemory(_memory.Id)).ShouldBeOfType<BadRequestObjectResult>();
    }

    public class GivenAMemoryForgottenEightDaysAgo
    {
        [Fact]
        public async Task Restore_ReturnsNotFound()
        {
            var harness = new MemoryApiHarness();
            var memory = harness.Repository.Seed(harness.AboutYou, AIMemoryStatus.Forgotten, dateModified: DateTime.UtcNow.AddDays(-8));

            (await harness.Restore().RestoreMemory(memory.Id)).ShouldBeOfType<NotFoundObjectResult>();
        }
    }

    public class GivenAHeldMemory
    {
        private readonly MemoryApiHarness _harness = new();
        private readonly AIMemory _held;

        public GivenAHeldMemory() => _held = _harness.Repository.Seed(_harness.AboutYou, AIMemoryStatus.Held);

        [Fact]
        public async Task Keep_ReturnsTheActiveMemory()
            => (await _harness.Keep().KeepMemory(_held.Id)).ShouldBeOfType<OkObjectResult>()
                .Value.ShouldBeOfType<MemoryResponseModel>().Status.ShouldBe("active");

        [Fact]
        public async Task KeepAnActiveMemory_ReturnsNotFound()
        {
            var active = _harness.Repository.Seed(_harness.AboutYou);

            (await _harness.Keep().KeepMemory(active.Id)).ShouldBeOfType<NotFoundObjectResult>();
        }
    }

    #endregion

    #region Shared spaces and unknown space types

    // MEM-15 AC6
    public class GivenASharedChatWithAReadOnlyRecipient
    {
        private readonly MemoryApiHarness _harness = new(new SharedSpaceResolver(canRead: true, canWrite: false));
        private readonly AIMemorySpace _chat = new("conversation", Guid.NewGuid());
        private readonly AIMemory _memory;

        public GivenASharedChatWithAReadOnlyRecipient() => _memory = _harness.Repository.Seed(_chat);

        [Fact]
        public async Task List_ReturnsTheMemories()
            => (await _harness.Space().GetMemoriesBySpace(_chat.SpaceType, _chat.SpaceKey)).ShouldBeOfType<OkObjectResult>()
                .Value.ShouldBeAssignableTo<IReadOnlyList<MemoryResponseModel>>()!.Single().Id.ShouldBe(_memory.Id);

        [Fact]
        public async Task List_SaysTheRecipientCannotEdit()
            => ((IReadOnlyList<MemoryResponseModel>)(await _harness.Space().GetMemoriesBySpace(_chat.SpaceType, _chat.SpaceKey))
                .ShouldBeOfType<OkObjectResult>().Value!).Single().CanEdit.ShouldBeFalse();

        // MEM-15 AC7
        [Fact]
        public async Task Delete_ReturnsNotFound()
            => (await _harness.Delete().DeleteMemory(_memory.Id)).ShouldBeOfType<NotFoundObjectResult>();

        [Fact]
        public async Task Delete_KeepsTheMemory()
        {
            await _harness.Delete().DeleteMemory(_memory.Id);

            _harness.Repository.Find(_memory.Id).ShouldNotBeNull();
        }
    }

    // MEM-09 AC6
    public class GivenNoResolverOwningSpaceTypeTeam
    {
        private readonly MemoryApiHarness _harness = new();

        [Fact]
        public async Task List_ReturnsNotFound()
            => (await _harness.Space().GetMemoriesBySpace("team", Guid.NewGuid())).ShouldBeOfType<NotFoundObjectResult>();

        [Fact]
        public async Task GetById_ReturnsNotFound()
        {
            var memory = _harness.Repository.Seed(new AIMemorySpace("team", Guid.NewGuid()));

            (await _harness.ById().GetMemoryById(memory.Id)).ShouldBeOfType<NotFoundObjectResult>();
        }
    }

    // MEM-09 AC3
    public class GivenAResolverThatDeniesReadOnSpaceX
    {
        private sealed class DenyingResolver : IAIMemorySpaceResolver
        {
            public IReadOnlyCollection<string> SpaceTypes { get; } = ["x"];

            public Task<AIMemorySpace?> ResolveSpaceAsync(AIMemorySpaceRunContext context, CancellationToken cancellationToken = default)
                => Task.FromResult<AIMemorySpace?>(null);

            public Task<bool> CanReadSpaceAsync(AIMemorySpace space, Guid userKey, CancellationToken cancellationToken = default) => Task.FromResult(false);

            public Task<bool> CanWriteSpaceAsync(AIMemorySpace space, Guid userKey, CancellationToken cancellationToken = default) => Task.FromResult(false);
        }

        [Fact]
        public async Task List_ReturnsNotFound()
        {
            var harness = new MemoryApiHarness(new DenyingResolver());
            var space = new AIMemorySpace("x", Guid.NewGuid());
            harness.Repository.Seed(space);

            (await harness.Space().GetMemoriesBySpace(space.SpaceType, space.SpaceKey)).ShouldBeOfType<NotFoundObjectResult>();
        }
    }

    #endregion

    #region Response shape and sign-in

    public class GivenAMemorySavedByADeletedUser
    {
        private readonly MemoryApiHarness _harness = new();

        [Fact]
        public async Task GetById_HasNoCreatedBy()
        {
            var memory = _harness.Repository.Seed(_harness.AboutYou, createdByUserKey: _harness.DeletedUserKey);

            (await _harness.ById().GetMemoryById(memory.Id)).ShouldBeOfType<OkObjectResult>()
                .Value.ShouldBeOfType<MemoryResponseModel>().CreatedBy.ShouldBeNull();
        }

        [Fact]
        public async Task GetById_NamesTheCreatorWhenKnown()
        {
            var memory = _harness.Repository.Seed(_harness.AboutYou);

            (await _harness.ById().GetMemoryById(memory.Id)).ShouldBeOfType<OkObjectResult>()
                .Value.ShouldBeOfType<MemoryResponseModel>().CreatedBy!.Key.ShouldBe(_harness.UserKey);
        }
    }

    public class GivenNobodyIsSignedIn
    {
        [Fact]
        public async Task GetMine_ReturnsUnauthorized()
            => (await new MemoryApiHarness { SignedIn = null }.Mine().GetMineMemories()).ShouldBeOfType<UnauthorizedObjectResult>();
    }

    #endregion
}
