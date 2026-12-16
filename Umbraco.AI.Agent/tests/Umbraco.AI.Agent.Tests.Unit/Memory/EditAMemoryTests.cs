// MEM-13 — Edit a memory (server side of AC1, AC2, AC6)
using Microsoft.AspNetCore.Mvc;
using Shouldly;
using Umbraco.AI.Agent.Core.Memory;
using Umbraco.AI.Agent.Web.Api.Management.Memory.Models;
using Xunit;

namespace Umbraco.AI.Agent.Tests.Unit.Memory;

// Real entry point: PUT memories/{id} (T14) over AIMemoryService. The dialog itself (counter, disabled
// Save, error under the field, dialog stays open) is checked by T18's live acceptance: the Agent
// backoffice has no test harness.
public class EditAMemoryTests
{
    private static MineMemoryResponseModel GetMine(MemoryApiHarness harness)
        => harness.Mine().GetMineMemories().GetAwaiter().GetResult()
            .ShouldBeOfType<OkObjectResult>().Value.ShouldBeOfType<MineMemoryResponseModel>();

    #region Happy path

    public class GivenAMemoryWhoseTextIsChanged
    {
        private readonly MemoryApiHarness _harness = new();
        private readonly AIMemory _memory;
        private readonly IActionResult _result;

        public GivenAMemoryWhoseTextIsChanged()
        {
            _memory = _harness.Repository.Seed(_harness.AboutYou, text: "old text");
            _result = _harness.Update().UpdateMemory(_memory.Id, new UpdateMemoryRequestModel { Text = "new text" }).GetAwaiter().GetResult();
        }

        // AC1
        [Fact]
        public void List_ShowsTheNewText() => GetMine(_harness).AboutYou.Single().Text.ShouldBe("new text");

        [Fact]
        public void Update_ReturnsTheMemory() => _result.ShouldBeOfType<OkObjectResult>().Value.ShouldBeOfType<MemoryResponseModel>().Text.ShouldBe("new text");

        [Fact]
        public void Update_KeepsDateCreated() => _harness.Repository.Find(_memory.Id)!.DateCreated.ShouldBe(_memory.DateCreated);

        [Fact]
        public void Update_KeepsTheSpace()
        {
            var stored = _harness.Repository.Find(_memory.Id)!;

            (stored.SpaceType, stored.SpaceKey).ShouldBe((_memory.SpaceType, _memory.SpaceKey));
        }
    }

    public class GivenAMemoryWithNoEndDateGivenOne
    {
        private readonly MemoryApiHarness _harness = new();

        public GivenAMemoryWithNoEndDateGivenOne()
        {
            var memory = _harness.Repository.Seed(_harness.AboutYou);
            _harness.Update().UpdateMemory(
                memory.Id,
                new UpdateMemoryRequestModel { Text = "new text", ExpiresAt = new DateTime(2027, 3, 1, 0, 0, 0, DateTimeKind.Utc) })
                .GetAwaiter().GetResult();
        }

        // AC2
        [Fact]
        public void List_ShowsTheEndDate() => GetMine(_harness).AboutYou.Single().ExpiresAt!.Value.Date.ShouldBe(new DateTime(2027, 3, 1));
    }

    // The API's expiresAt is the exclusive end the remember tool stores (the start of the day after the chosen
    // date); the dialog shows one day earlier and sends it back one day later. Saving twice must not move it.
    public class GivenAMemoryWithAStoredEndSavedTwiceUnchanged
    {
        private readonly MemoryApiHarness _harness = new();
        private readonly AIMemory _memory;

        public GivenAMemoryWithAStoredEndSavedTwiceUnchanged()
        {
            _memory = _harness.Repository.Seed(_harness.AboutYou);
            var end = new DateTime(2027, 3, 2, 0, 0, 0, DateTimeKind.Utc);
            for (var i = 0; i < 2; i++)
            {
                _harness.Update().UpdateMemory(_memory.Id, new UpdateMemoryRequestModel { Text = "new text", ExpiresAt = end }).GetAwaiter().GetResult();
            }
        }

        [Fact]
        public void Stored_KeepsTheExclusiveEnd() => _harness.Repository.Find(_memory.Id)!.ExpiresAt.ShouldBe(new DateTime(2027, 3, 2, 0, 0, 0, DateTimeKind.Utc));

        [Fact]
        public void List_ReturnsTheStoredEndAsUtc() => GetMine(_harness).AboutYou.Single().ExpiresAt.ShouldBe(new DateTime(2027, 3, 2, 0, 0, 0, DateTimeKind.Utc));
    }

    #endregion

    #region Sad path

    public class GivenTextThatLooksLikeAnApiKey
    {
        private readonly MemoryApiHarness _harness = new();
        private readonly AIMemory _memory;
        private readonly IActionResult _result;

        public GivenTextThatLooksLikeAnApiKey()
        {
            _memory = _harness.Repository.Seed(_harness.AboutYou, text: "old text");
            _result = _harness.Update().UpdateMemory(_memory.Id, new UpdateMemoryRequestModel { Text = "sk-" + new string('a', 40) })
                .GetAwaiter().GetResult();
        }

        // AC6
        [Fact]
        public void Update_ReturnsBadRequest() => _result.ShouldBeOfType<BadRequestObjectResult>();

        [Fact]
        public void Update_CarriesTheSecretOperationStatus()
            => _result.ShouldBeOfType<BadRequestObjectResult>().Value.ShouldBeOfType<ProblemDetails>()
                .Extensions["operationStatus"].ShouldBe("SecretRefused");

        [Fact]
        public void Update_KeepsTheOldText() => _harness.Repository.Find(_memory.Id)!.Text.ShouldBe("old text");
    }

    // The service runs no save checks, so a Decision check's refusal has to be honoured by the API too.
    public class GivenACheckAfterTheRulesThatRefusesTheText
    {
        private readonly MemoryApiHarness _harness = new();
        private readonly AIMemory _memory;

        public GivenACheckAfterTheRulesThatRefusesTheText()
        {
            _harness.AddSaveCheck(new FixedSaveCheck(AIMemorySaveCheckResult.NotSaved(AIMemoryHoldReasons.Secret)));
            _memory = _harness.Repository.Seed(_harness.AboutYou, text: "old text");
        }

        [Fact]
        public async Task Update_ReturnsBadRequest()
            => (await _harness.Update().UpdateMemory(_memory.Id, new UpdateMemoryRequestModel { Text = "fine text" })).ShouldBeOfType<BadRequestObjectResult>();

        [Fact]
        public async Task Update_KeepsTheOldText()
        {
            await _harness.Update().UpdateMemory(_memory.Id, new UpdateMemoryRequestModel { Text = "fine text" });

            _harness.Repository.Find(_memory.Id)!.Text.ShouldBe("old text");
        }
    }

    // "Held" is for text lifted from outside content; a person's own edit has none.
    public class GivenACheckThatWouldHoldTheText
    {
        private readonly MemoryApiHarness _harness = new();
        private readonly AIMemory _memory;

        public GivenACheckThatWouldHoldTheText()
        {
            _harness.AddSaveCheck(new FixedSaveCheck(AIMemorySaveCheckResult.Held(AIMemoryHoldReasons.InstructionLike)));
            _memory = _harness.Repository.Seed(_harness.AboutYou, text: "old text");
        }

        [Fact]
        public async Task Update_Succeeds()
            => (await _harness.Update().UpdateMemory(_memory.Id, new UpdateMemoryRequestModel { Text = "fine text" })).ShouldBeOfType<OkObjectResult>();
    }

    // No write access means no checks: nothing is sent to a model for a memory the user can't change.
    public class GivenAMemoryTheUserMayOnlyRead
    {
        private sealed class ReadOnlyResolver : IAIMemorySpaceResolver
        {
            public IReadOnlyCollection<string> SpaceTypes { get; } = ["conversation"];

            public Task<AIMemorySpace?> ResolveSpaceAsync(AIMemorySpaceRunContext context, CancellationToken cancellationToken = default)
                => Task.FromResult<AIMemorySpace?>(null);

            public Task<bool> CanReadSpaceAsync(AIMemorySpace space, Guid userKey, CancellationToken cancellationToken = default) => Task.FromResult(true);

            public Task<bool> CanWriteSpaceAsync(AIMemorySpace space, Guid userKey, CancellationToken cancellationToken = default) => Task.FromResult(false);
        }

        private readonly MemoryApiHarness _harness = new(new ReadOnlyResolver());
        private readonly FixedSaveCheck _check = new(null);
        private readonly AIMemory _memory;

        public GivenAMemoryTheUserMayOnlyRead()
        {
            _harness.AddSaveCheck(_check);
            _memory = _harness.Repository.Seed(new AIMemorySpace("conversation", Guid.NewGuid()));
        }

        [Fact]
        public async Task Update_ReturnsNotFound()
            => (await _harness.Update().UpdateMemory(_memory.Id, new UpdateMemoryRequestModel { Text = "new" })).ShouldBeOfType<NotFoundObjectResult>();

        [Fact]
        public async Task Update_RunsNoChecks()
        {
            await _harness.Update().UpdateMemory(_memory.Id, new UpdateMemoryRequestModel { Text = "new" });

            _check.Calls.ShouldBe(0);
        }
    }

    public class GivenEmptyOrOverlongText
    {
        private readonly MemoryApiHarness _harness = new();
        private readonly FixedSaveCheck _check = new(null);
        private readonly AIMemory _memory;

        public GivenEmptyOrOverlongText()
        {
            _harness.AddSaveCheck(_check);
            _memory = _harness.Repository.Seed(_harness.AboutYou);
        }

        [Fact]
        public async Task EmptyText_ReturnsBadRequest()
            => (await _harness.Update().UpdateMemory(_memory.Id, new UpdateMemoryRequestModel { Text = "  " })).ShouldBeOfType<BadRequestObjectResult>();

        [Fact]
        public async Task TextOver300Characters_ReturnsBadRequest()
            => (await _harness.Update().UpdateMemory(_memory.Id, new UpdateMemoryRequestModel { Text = new string('a', 301) })).ShouldBeOfType<BadRequestObjectResult>();

        [Fact]
        public async Task TextOver300Characters_IsNotSentToTheChecks()
        {
            await _harness.Update().UpdateMemory(_memory.Id, new UpdateMemoryRequestModel { Text = new string('a', 301) });

            _check.Calls.ShouldBe(0);
        }
    }

    public class GivenAnotherUsersMemory
    {
        private readonly MemoryApiHarness _harness = new();
        private readonly AIMemory _theirs;

        public GivenAnotherUsersMemory()
            => _theirs = _harness.Repository.Seed(new AIMemorySpace(AIMemorySpaceTypes.User, Guid.NewGuid()), text: "theirs");

        [Fact]
        public async Task Update_ReturnsNotFound()
            => (await _harness.Update().UpdateMemory(_theirs.Id, new UpdateMemoryRequestModel { Text = "mine now" })).ShouldBeOfType<NotFoundObjectResult>();

        [Fact]
        public async Task Update_KeepsTheirText()
        {
            await _harness.Update().UpdateMemory(_theirs.Id, new UpdateMemoryRequestModel { Text = "mine now" });

            _harness.Repository.Find(_theirs.Id)!.Text.ShouldBe("theirs");
        }
    }

    #endregion
}
