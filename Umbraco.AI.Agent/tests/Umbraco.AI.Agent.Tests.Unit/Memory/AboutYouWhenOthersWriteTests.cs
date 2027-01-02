using Microsoft.Extensions.AI;

using Shouldly;

using Umbraco.AI.Agent.Core.Memory;

using Xunit;

namespace Umbraco.AI.Agent.Tests.Unit.Memory;

// "About you" notes in a chat other people can write in: a run doesn't load the ones saved earlier, can still save,
// and points to the user's own list for the ones it can't see. Real entry point: AIMemoryContextProvider and its tools.
public class AboutYouWhenOthersWriteTests
{
    private const string Personal = "Likes tea in the afternoon";
    private const string Shared = "Headings are short in this project";
    private const string OwnList = "'Your AI memory' list in their user profile";

    private static async Task<MemoryProviderHarness> ChatWithBothNotesAsync()
    {
        var harness = new MemoryProviderHarness();
        await harness.RunTurnAsync(
            null,
            null,
            ("remember", new { text = Personal, layer = "about_you" }),
            ("remember", new { text = Shared, layer = "space" }));
        return harness;
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public async Task AboutYouNotes_AreLoadedOnlyWhenNobodyElseCanWrite(bool othersCanWrite, bool loaded)
    {
        var harness = await ChatWithBothNotesAsync();
        harness.OthersCanWrite = othersCanWrite;

        var turn = await harness.RunTurnAsync();

        turn.Block!.Contains(Personal).ShouldBe(loaded);
    }

    [Fact]
    public async Task WithoutAStoreForChats_AboutYouNotesAreLoaded()
    {
        var harness = await ChatWithBothNotesAsync();

        var turn = await harness.RunTurnAsync();

        turn.Block!.ShouldContain(Personal);
    }

    [Fact]
    public async Task WhenAskingWhoCanWriteFails_AboutYouNotesAreNotLoaded()
    {
        var harness = await ChatWithBothNotesAsync();
        harness.AudienceFails = true;

        var turn = await harness.RunTurnAsync();

        turn.Block!.ShouldNotContain(Personal);
    }

    [Fact]
    public async Task TheSpacesNotes_AreStillLoaded()
    {
        var harness = await ChatWithBothNotesAsync();
        harness.OthersCanWrite = true;

        var turn = await harness.RunTurnAsync();

        turn.Block!.ShouldContain(Shared);
    }

    [Fact]
    public async Task TheBlock_SaysEarlierAboutYouNotesAreNotShown()
    {
        var harness = new MemoryProviderHarness { OthersCanWrite = true };

        var turn = await harness.RunTurnAsync();

        turn.Block!.ShouldSatisfyAllConditions(
            block => block.ShouldContain(AIMemoryPrompt.AboutYouHiddenLine),
            block => block.ShouldContain("layer 'about_you' for lasting facts"),
            block => block.ShouldNotContain("About the user:"));
    }

    [Fact]
    public async Task WhereNobodyElseCanWrite_TheBlockIsAsInAHostWithoutStoredChats()
    {
        var harness = await ChatWithBothNotesAsync();
        var without = await harness.RunTurnAsync();
        harness.OthersCanWrite = false;

        var turn = await harness.RunTurnAsync();

        turn.Block.ShouldBe(without.Block);
    }

    [Fact]
    public async Task TheFrozenList_DropsAboutYouNotesOnceOthersCanWrite_AndLoadsThemAgainAfter()
    {
        var harness = await ChatWithBothNotesAsync();
        harness.OthersCanWrite = false;
        var before = await harness.RunTurnAsync();

        harness.OthersCanWrite = true;
        var shared = await harness.RunTurnAsync(before.Session);
        harness.OthersCanWrite = false;
        var after = await harness.RunTurnAsync(shared.Session);

        (before.SerializedSession.Contains(Personal),
            shared.SerializedSession.Contains(Personal),
            shared.Block!.Contains(Personal),
            (shared.PendingSystemMessage ?? string.Empty).Contains("removed"),
            after.Block!.Contains(Personal))
            .ShouldBe((true, false, false, false, true));
    }

    [Fact]
    public async Task ANoteSavedAboutTheUserElsewhere_IsNotInTheChangeNote()
    {
        var harness = new MemoryProviderHarness { OthersCanWrite = true };
        var first = await harness.RunTurnAsync();
        await new MemoryProviderHarness(harness.Memory).RunTurnAsync(null, null, ("remember", new { text = Personal, layer = "about_you" }));

        var turn = await harness.RunTurnAsync(first.Session);

        (turn.PendingSystemMessage ?? string.Empty).ShouldNotContain(Personal);
    }

    [Fact]
    public async Task SavingAboutTheUser_StillSavesIt()
    {
        var harness = new MemoryProviderHarness { OthersCanWrite = true };
        await harness.RunTurnAsync(null, null, ("remember", new { text = Personal, layer = "about_you" }));
        harness.OthersCanWrite = false;

        var later = await harness.RunTurnAsync();

        later.Block!.ShouldContain(Personal);
    }

    [Fact]
    public async Task TheRunsOwnEarlierSave_StaysInTheModelsHistory()
    {
        var harness = new MemoryProviderHarness { OthersCanWrite = true };
        var first = await harness.RunTurnAsync(null, null, ("remember", new { text = Personal, layer = "about_you" }));

        var turn = await harness.RunTurnAsync(first.Session);

        var contents = turn.SentMessages.SelectMany(m => m.Contents).ToList();
        (contents.OfType<FunctionCallContent>().Single().Arguments!["text"]!.ToString(),
            contents.OfType<FunctionResultContent>().Single().Result!.ToString()!.Contains(Personal))
            .ShouldBe((Personal, true));
    }

    [Theory]
    [InlineData("about_you")]
    [InlineData("space")]
    public async Task ASavesAnswer_CarriesTheText(string layer)
    {
        var tools = new MemoryToolsHarness(aboutYouHidden: true);

        var result = await tools.CallAsync("remember", new { text = Personal, layer });

        result.GetProperty("memory").GetProperty("text").GetString().ShouldBe(Personal);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ForgettingANoteTheRunCantSee_PointsToTheUsersOwnList(bool aboutYouHidden)
    {
        var tools = new MemoryToolsHarness(aboutYouHidden: aboutYouHidden);

        var result = await tools.CallAsync("forget", new { id = Guid.NewGuid().ToString("N")[..8] });

        (MemoryToolsHarness.Reason(result)?.Contains(OwnList) ?? false).ShouldBe(aboutYouHidden);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ReplacingANoteTheRunCantSee_PointsToTheUsersOwnList(bool aboutYouHidden)
    {
        var tools = new MemoryToolsHarness(aboutYouHidden: aboutYouHidden);

        var result = await tools.CallAsync(
            "remember",
            new { text = Personal, layer = "about_you", replaces = new[] { Guid.NewGuid().ToString("N")[..8] } });

        MemoryToolsHarness.Reason(result)!.Contains(OwnList).ShouldBe(aboutYouHidden);
    }

    [Theory]
    [InlineData("about_you", true, false)]
    [InlineData("about_you", false, true)]
    [InlineData("space", true, true)]
    public async Task AFullMemory_AsksForMergingOnlyWhereTheModelCanSeeTheNotes(string layer, bool aboutYouHidden, bool asksToMerge)
    {
        var tools = new MemoryToolsHarness(aboutYouHidden: aboutYouHidden);
        var space = layer == "about_you" ? tools.Run.AboutYouSpace : tools.Run.Space!;
        for (var i = 0; i < AIMemoryLimits.MaxActiveIn(space.SpaceType); i++)
        {
            await tools.Memory.Service.SaveMemoryAsync(
                new AIMemorySaveRequest { Space = space, Text = $"Note {i}" }, tools.Memory.UserKey);
        }

        var reason = MemoryToolsHarness.Reason(await tools.CallAsync("remember", new { text = "One more", layer }))!;

        (reason.Contains("merge or forget"), reason.Contains(OwnList)).ShouldBe((asksToMerge, !asksToMerge));
    }
}
