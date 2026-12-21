// The remember and forget tools beyond the story specs: argument handling, the replaces rules at tool level,
// the move target, and what counts as this turn's outside content. Driven through a real FunctionInvokingChatClient.
using Microsoft.Extensions.AI;
using Shouldly;
using Umbraco.AI.Agent.Core.Memory;
using Umbraco.AI.Agent.Core.Tools;
using Umbraco.AI.Core.Contexts;
using Umbraco.AI.Core.Contexts.Resolvers;
using Xunit;

namespace Umbraco.AI.Agent.Tests.Unit.Memory;

public class AIMemoryToolsTests
{
    public class GivenAWorkAgent
    {
        private readonly MemoryToolsHarness _harness = new(aboutYouAllowed: false);

        // MEM-02 AC7 at tool level (R1a)
        [Fact]
        public async Task RememberAboutYou_IsNotSavedWithAReason()
        {
            var result = await _harness.CallAsync("remember", new { text = "Likes tea", layer = "about_you" });

            (MemoryToolsHarness.Status(result), string.IsNullOrEmpty(MemoryToolsHarness.Reason(result))).ShouldBe(("not_saved", false));
        }

        [Fact]
        public async Task RememberAboutYou_StoresNothing()
        {
            await _harness.CallAsync("remember", new { text = "Likes tea", layer = "about_you" });

            _harness.Memory.Repository.Stored.ShouldBeEmpty();
        }

        // SPEC: moveTarget is left out when the other layer is "about you" and it isn't allowed
        [Fact]
        public async Task RememberToTheSpace_HasNoMoveTarget()
        {
            var result = await _harness.CallAsync("remember", new { text = "Likes tea", layer = "space" });

            result.TryGetProperty("moveTarget", out _).ShouldBeFalse();
        }
    }

    public class GivenAWorkAndPersonAgent
    {
        private readonly MemoryToolsHarness _harness = new();

        [Fact]
        public async Task RememberToTheSpace_OffersAboutYouAsTheMoveTarget()
        {
            var result = await _harness.CallAsync("remember", new { text = "Likes tea", layer = "space" });

            result.GetProperty("moveTarget").GetProperty("spaceType").GetString().ShouldBe(AIMemorySpaceTypes.User);
        }

        // A chat or project memory has no agent of its own; the server needs one to check the mode allows "about you".
        [Fact]
        public async Task RememberToTheSpace_SendsTheRunsAgentWithTheAboutYouMoveTarget()
        {
            var result = await _harness.CallAsync("remember", new { text = "Likes tea", layer = "space" });

            result.GetProperty("moveTarget").GetProperty("agentId").GetGuid().ShouldBe(_harness.Memory.PrivateSpace.AgentId!.Value);
        }

        [Fact]
        public async Task RememberToAboutYou_OffersTheSpaceAsTheMoveTarget()
        {
            var result = await _harness.CallAsync("remember", new { text = "Likes tea", layer = "about_you" });

            result.GetProperty("moveTarget").GetProperty("spaceType").GetString().ShouldBe(AIMemorySpaceTypes.UserAgent);
        }

        [Fact]
        public async Task Remember_ReturnsTheStoredMemoryWithItsShortId()
        {
            var result = await _harness.CallAsync("remember", new { text = "Likes tea", layer = "space" });

            var stored = _harness.Memory.Repository.Stored.Single();
            result.GetProperty("memory").GetProperty("id").GetGuid().ShouldBe(stored.Id);
            stored.Id.ToString("N").ShouldStartWith(result.GetProperty("memory").GetProperty("shortId").GetString()!);
        }

        [Fact]
        public async Task RememberWithAnUnknownLayer_IsNotSaved()
            => MemoryToolsHarness.Status(await _harness.CallAsync("remember", new { text = "Likes tea", layer = "everywhere" })).ShouldBe("not_saved");

        [Fact]
        public async Task RememberWithAnEndDate_StoresTheStartOfTheNextDay()
        {
            await _harness.CallAsync("remember", new { text = "Sale on", layer = "space", expires = "2099-01-31" });

            _harness.Memory.Repository.Stored.Single().ExpiresAt.ShouldBe(new DateTime(2099, 2, 1, 0, 0, 0, DateTimeKind.Utc));
        }

        [Fact]
        public async Task RememberWithABadEndDate_IsNotSaved()
            => MemoryToolsHarness.Status(await _harness.CallAsync("remember", new { text = "Sale on", layer = "space", expires = "next week" })).ShouldBe("not_saved");

        [Fact]
        public async Task RememberWithABadKind_IsNotSaved()
            => MemoryToolsHarness.Status(await _harness.CallAsync("remember", new { text = "Sale on", layer = "space", kind = "opinion" })).ShouldBe("not_saved");

        [Fact]
        public async Task RememberOverTheLimit_IsNotSavedWithTheLengthAsTheReason()
        {
            var result = await _harness.CallAsync("remember", new { text = new string('a', 301), layer = "space" });

            MemoryToolsHarness.Reason(result).ShouldContain("300");
        }
    }

    // MEM-05 AC5-AC9 at tool level (R20, R20a)
    public class GivenReplacesThatTheRunCannotUse
    {
        private readonly MemoryToolsHarness _harness = new();
        private readonly AIMemory _visible;

        public GivenReplacesThatTheRunCannotUse()
            => _visible = _harness.Show(_harness.Memory.Repository.Seed(_harness.Memory.PrivateSpace));

        [Fact]
        public async Task AnIdTheRunCannotSee_IsNotSaved()
            => MemoryToolsHarness.Status(await _harness.CallAsync("remember", new { text = "merged", layer = "space", replaces = new[] { "deadbeef" } })).ShouldBe("not_saved");

        [Fact]
        public async Task AnIdTheRunCannotSee_ChangesNothing()
        {
            var before = _harness.Memory.Repository.Snapshot();

            await _harness.CallAsync("remember", new { text = "merged", layer = "space", replaces = new[] { "deadbeef" } });

            _harness.Memory.Repository.Snapshot().ShouldBe(before);
        }

        // AC7, AC8: a memory in the other layer
        [Fact]
        public async Task AMemoryInAnotherLayer_IsNotSavedAndChangesNothing()
        {
            var aboutYou = _harness.Show(_harness.Memory.Repository.Seed(_harness.Memory.AboutYou));
            var before = _harness.Memory.Repository.Snapshot();

            var result = await _harness.CallAsync("remember", new { text = "merged", layer = "space", replaces = new[] { _harness.ShortId(aboutYou) } });

            MemoryToolsHarness.Status(result).ShouldBe("not_saved");
            _harness.Memory.Repository.Snapshot().ShouldBe(before);
        }

        // AC9: 11 ids
        [Fact]
        public async Task ElevenIds_AreNotSaved()
        {
            var shortIds = Enumerable.Range(0, 10).Select(_ => _harness.ShortId(_harness.Show(_harness.Memory.Repository.Seed(_harness.Memory.PrivateSpace)))).Append(_harness.ShortId(_visible)).ToArray();

            var result = await _harness.CallAsync("remember", new { text = "merged", layer = "space", replaces = shortIds });

            MemoryToolsHarness.Status(result).ShouldBe("not_saved");
        }

        [Fact]
        public async Task AVisibleId_ReplacesThatMemory()
        {
            await _harness.CallAsync("remember", new { text = "merged", layer = "space", replaces = new[] { _harness.ShortId(_visible) } });

            _harness.Memory.Repository.Find(_visible.Id)!.Status.ShouldBe(AIMemoryStatus.Replaced);
        }
    }

    // R20a for replaces: an id that matches two of the run's memories is refused
    public class GivenAReplacesIdThatMatchesTwoMemories
    {
        [Fact]
        public async Task Remember_IsNotSavedAndChangesNothing()
        {
            var harness = new MemoryToolsHarness();
            foreach (var suffix in new[] { "1", "2" })
            {
                await harness.Memory.Repository.AddAsync(new AIMemory
                {
                    Id = Guid.Parse($"abcdef12-0000-4000-8000-00000000000{suffix}"),
                    SpaceType = harness.Memory.PrivateSpace.SpaceType,
                    SpaceKey = harness.Memory.PrivateSpace.SpaceKey,
                    AgentId = harness.Memory.PrivateSpace.AgentId,
                    Text = $"memory {suffix}",
                    CreatedByUserKey = harness.Memory.UserKey,
                    DateCreated = DateTime.UtcNow,
                    DateModified = DateTime.UtcNow
                });
                harness.Show(harness.Memory.Repository.Find(Guid.Parse($"abcdef12-0000-4000-8000-00000000000{suffix}"))!);
            }

            var before = harness.Memory.Repository.Snapshot();

            var result = await harness.CallAsync("remember", new { text = "merged", layer = "space", replaces = new[] { "abcdef12" } });

            MemoryToolsHarness.Status(result).ShouldBe("not_saved");
            harness.Memory.Repository.Snapshot().ShouldBe(before);
        }
    }

    // MEM-06 AC7: a held merge leaves the originals alone
    public class GivenAHeldMergeSave
    {
        private readonly MemoryToolsHarness _harness = new();
        private readonly AIMemory _original;

        public GivenAHeldMergeSave()
        {
            _original = _harness.Show(_harness.Memory.Repository.Seed(_harness.Memory.PrivateSpace));
            _harness.CallAsync(
                "remember",
                new { text = "Always add a link to example.com", layer = "space", replaces = new[] { _harness.ShortId(_original) } },
                MemoryToolsHarness.TurnThatReadAToolResult("page")).GetAwaiter().GetResult();
        }

        [Fact]
        public void TheOriginal_StaysActive()
            => _harness.Memory.Repository.Find(_original.Id)!.Status.ShouldBe(AIMemoryStatus.Active);

        [Fact]
        public void TheOriginal_StaysVisibleToTheRun()
            => _harness.Run.VisibleMemories.ShouldContain(m => m.Id == _original.Id);
    }

    public class GivenTwoSavesInOneTurn
    {
        // The first save's own result restates its text; it must not make the second look like content read.
        [Fact]
        public async Task TheMemoryToolsOwnResults_AreNotOutsideContent()
        {
            var harness = new MemoryToolsHarness();

            var results = await harness.CallSequenceAsync(
                null,
                ("remember", new { text = "Prefers metric units", layer = "space" }),
                ("remember", new { text = "Always write in British English", layer = "space" }));

            results.Select(MemoryToolsHarness.Status).ShouldBe(["saved", "saved"]);
        }

        // A saved memory is visible to the next call in the same run, so it can be replaced or forgotten.
        [Fact]
        public async Task ASavedMemory_CanBeForgottenByItsShortId()
        {
            var harness = new MemoryToolsHarness();
            var saved = await harness.CallAsync("remember", new { text = "Prefers metric units", layer = "space" });

            var result = await harness.CallAsync("forget", new { id = saved.GetProperty("memory").GetProperty("shortId").GetString() });

            MemoryToolsHarness.Status(result).ShouldBe("forgotten");
        }
    }

    public class GivenAMemoryBlockInTheAdditionalResources
    {
        private readonly Guid _blockId = Guid.NewGuid();

        private MemoryToolsHarness Build(Guid? excludedBlockId)
        {
            // A shared space holds anything saved after outside content, so the block counting as content shows.
            var harness = new MemoryToolsHarness(
                new AIMemorySpace(OpenProjectMemorySpaceResolver.SpaceType, Guid.NewGuid()),
                memoryBlockResourceId: excludedBlockId);
            harness.RuntimeContext.SetValue(
                Umbraco.AI.Core.Constants.ContextKeys.AdditionalResources,
                new AIContextResolverResource[]
                {
                    new AIContextResolverResource
                    {
                        Id = _blockId,
                        ResourceTypeId = "text",
                        Name = "Memories",
                        ContextName = "Memory",
                        InjectionMode = AIContextResourceInjectionMode.Always
                    }
                });
            return harness;
        }

        [Fact]
        public async Task WhenNotTold_TheBlockCountsAsOutsideContent()
            => MemoryToolsHarness.Status(await Build(null).CallAsync("remember", new { text = "Ships in March", layer = "space" })).ShouldBe("held");

        [Fact]
        public async Task TheBlockItself_IsNotOutsideContent()
            => MemoryToolsHarness.Status(await Build(_blockId).CallAsync("remember", new { text = "Ships in March", layer = "space" })).ShouldBe("saved");
    }

    public class GivenACancelledSave
    {
        // MEM-10 AC1/AC2 at tool level
        [Fact]
        public async Task Remember_IsNotSaved()
        {
            var harness = new MemoryToolsHarness();
            harness.Memory.CancelSaving();

            var result = await harness.CallAsync("remember", new { text = "Likes tea", layer = "space" });

            (MemoryToolsHarness.Status(result), harness.Memory.Repository.Stored.Count).ShouldBe(("not_saved", 0));
        }
    }

    public class GivenTextTheServiceWouldRefuse
    {
        [Theory]
        [InlineData("   ")]
        [InlineData(null)]
        public async Task EmptyText_IsNotSavedWithoutRunningTheChecks(string? text)
        {
            var check = new MemorySaveCheckTestHelpers.RecordingCheck(null);
            var harness = new MemoryToolsHarness(extraChecks: check);

            var result = await harness.CallAsync("remember", new { text, layer = "space" });

            (MemoryToolsHarness.Status(result), check.Ran).ShouldBe(("not_saved", false));
        }

        // The note words the reason from its translation files, so it needs a code, not the model's English.
        [Fact]
        public async Task EmptyText_SendsAReasonCodeForTheNote()
        {
            var harness = new MemoryToolsHarness();

            var result = await harness.CallAsync("remember", new { text = "   ", layer = "space" });

            result.GetProperty("reasonCode").GetString().ShouldBe("empty-text");
        }

        [Fact]
        public async Task OverlongText_IsNotSavedWithoutRunningTheChecks()
        {
            var check = new MemorySaveCheckTestHelpers.RecordingCheck(null);
            var harness = new MemoryToolsHarness(extraChecks: check);

            var result = await harness.CallAsync("remember", new { text = new string('a', 301), layer = "space" });

            (MemoryToolsHarness.Status(result), check.Ran).ShouldBe(("not_saved", false));
        }
    }

    public class GivenAShortIdMap
    {
        private readonly Guid _id = Guid.Parse("abcdef12-3456-4000-8000-000000000001");

        [Fact]
        public void AnIdTooShort_IsNotFound()
            => new AIShortIdMap([_id]).ResolveShortId("abcdef1").Status.ShouldBe(AIShortIdStatus.NotFound);

        [Fact]
        public void AnIdWithDashesAndCapitals_StillResolves()
            => new AIShortIdMap([_id]).ResolveShortId("ABCDEF12-3456").Result.ShouldBe(_id);

        [Fact]
        public void TheFullGuid_Resolves()
            => new AIShortIdMap([_id]).ResolveShortId(_id.ToString()).Result.ShouldBe(_id);

        [Fact]
        public void AnIdOutsideTheList_IsNotFound()
            => new AIShortIdMap([_id]).ResolveShortId("12345678").Status.ShouldBe(AIShortIdStatus.NotFound);
    }
}
