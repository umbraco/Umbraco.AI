using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

using Moq;

using NUnit.Framework;

using Shouldly;

using Umbraco.AI.Agent.Conversations.Core;
using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Conversations.Persistence;
using Umbraco.AI.Agent.Conversations.Persistence.Conversations;
using Umbraco.AI.Agent.Copilot.Workspace.Tests.Integration.Fixtures;
using Umbraco.AI.Core.Contexts.ResourceTypes;
using Umbraco.AI.Core.EditableModels;
using Umbraco.Cms.Core.Configuration.Models;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Persistence.EFCore.Scoping;
using Umbraco.Cms.Tests.Common.Testing;
using Umbraco.Cms.Tests.Integration.Testing;
using Umbraco.Extensions;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Integration;

/// <summary>
/// The run lock on SQLite: one run at a time, and only the run holding it can keep or free it.
/// </summary>
[TestFixture]
[UmbracoTest(Database = UmbracoTestOptions.Database.NewEmptyPerTest)]
internal sealed class ConversationRunLockTests : UmbracoIntegrationTest
{
    private readonly Guid _owner = Guid.NewGuid();
    private readonly Guid _member = Guid.NewGuid();
    private readonly ManualTimeProvider _clock = new();

    private EFCoreAIConversationRepository _conversations = null!;
    private AIConversationRunLock _lock = null!;
    private Guid _chat;

    protected override void SetUpTestConfiguration(IConfigurationBuilder configBuilder)
    {
        base.SetUpTestConfiguration(configBuilder);

        configBuilder.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Tests:Database:DatabaseType"] = "Sqlite",
            ["Tests:Database:PrepareThreadCount"] = "4",
            ["Tests:Database:SchemaDatabaseCount"] = "4",
            ["Tests:Database:EmptyDatabasesCount"] = "2",
        });
    }

    protected override void CustomTestSetup(IUmbracoBuilder builder)
    {
        base.CustomTestSetup(builder);

        builder.Services.AddUmbracoDbContext<UmbracoAIConversationsDbContext>(
            (options, connectionString, providerName, _) =>
                UmbracoAIConversationsDbContext.ConfigureProvider(options, connectionString, providerName),
            shareUmbracoConnection: true);
    }

    [SetUp]
    public async Task CreateChat()
    {
        await using (var db = CreateDbContext())
        {
            await db.Database.MigrateAsync();
        }

        var scopes = GetRequiredService<IEFCoreScopeProvider<UmbracoAIConversationsDbContext>>();
        var factory = new AIConversationEntityFactory(
            Mock.Of<IAIEditableModelSerializer>(), new AIContextResourceTypeCollection(() => []));
        _conversations = new EFCoreAIConversationRepository(scopes, factory);
        _lock = new AIConversationRunLock(scopes, _clock);
        _chat = (await _conversations.CreateAsync(new AIConversation { UserKey = _owner })).Id;
    }

    [Test]
    public async Task FirstTakeGetsTheLock()
    {
        var result = await _lock.TryTakeAsync(_chat, _member);

        result.LockId.ShouldNotBeNull();
        (await RowAsync()).ShouldBe((result.LockId, _member, _clock.GetUtcNow().UtcDateTime));
    }

    [Test]
    public async Task SecondTakeFailsAndSaysWhoHoldsIt()
    {
        await TakeAsync(_member);

        var result = await _lock.TryTakeAsync(_chat, _owner);

        result.ShouldBe(new AIConversationRunLockResult(null, _member));
    }

    [Test]
    public async Task LockIsStillHeldJustBeforeItGoesStale()
    {
        await TakeAsync(_member);
        _clock.Advance(TimeSpan.FromSeconds(89));

        (await _lock.TryTakeAsync(_chat, _owner)).LockId.ShouldBeNull();
    }

    [Test]
    public async Task StaleLockCanBeTaken()
    {
        await TakeAsync(_member);
        _clock.Advance(TimeSpan.FromSeconds(90));

        var result = await _lock.TryTakeAsync(_chat, _owner);

        result.LockId.ShouldNotBeNull();
        (await RowAsync()).ShouldBe((result.LockId, _owner, _clock.GetUtcNow().UtcDateTime));
    }

    [Test]
    public async Task HeartbeatKeepsTheLockFromGoingStale()
    {
        Guid run = await TakeAsync(_member);
        _clock.Advance(TimeSpan.FromSeconds(60));

        (await _lock.HeartbeatAsync(_chat, run)).ShouldBeTrue();
        _clock.Advance(TimeSpan.FromSeconds(60));

        (await _lock.TryTakeAsync(_chat, _owner)).LockId.ShouldBeNull();
    }

    [Test]
    public async Task ReleaseFreesTheLock()
    {
        Guid run = await TakeAsync(_member);

        await _lock.ReleaseAsync(_chat, run);

        (await RowAsync()).ShouldBe((null, null, null));
        (await _lock.TryTakeAsync(_chat, _owner)).LockId.ShouldNotBeNull();
    }

    // The same user in two tabs, or someone else: either way the older run has lost the lock.
    [Test]
    public async Task ReleaseFromATakenOverRunLeavesTheNewHolder([Values] bool sameUser)
    {
        Guid oldRun = await TakeAsync(_member);
        _clock.Advance(TimeSpan.FromSeconds(90));
        Guid newRun = await TakeAsync(sameUser ? _member : _owner);
        var held = await RowAsync();

        await _lock.ReleaseAsync(_chat, oldRun);

        newRun.ShouldNotBe(oldRun);
        (await RowAsync()).ShouldBe(held);
    }

    [Test]
    public async Task HeartbeatFromATakenOverRunLeavesTheNewHolder([Values] bool sameUser)
    {
        Guid oldRun = await TakeAsync(_member);
        _clock.Advance(TimeSpan.FromSeconds(90));
        await TakeAsync(sameUser ? _member : _owner);
        var held = await RowAsync();
        _clock.Advance(TimeSpan.FromSeconds(30));

        (await _lock.HeartbeatAsync(_chat, oldRun)).ShouldBeFalse();

        (await RowAsync()).ShouldBe(held);
    }

    [Test]
    public async Task DeletedConversationIsNotAnError()
    {
        Guid run = await TakeAsync(_member);
        await _conversations.DeleteAsync(_chat, _owner);

        (await _lock.HeartbeatAsync(_chat, run)).ShouldBeFalse();
        await Should.NotThrowAsync(() => _lock.ReleaseAsync(_chat, run));
        (await _lock.TryTakeAsync(_chat, _member)).ShouldBe(new AIConversationRunLockResult(null, null));
    }

    [Test]
    public async Task ReleaseWorksAfterTheRequestIsCancelled()
    {
        using var request = new CancellationTokenSource();
        var run = (await _lock.TryTakeAsync(_chat, _member, request.Token)).LockId!.Value;
        await request.CancelAsync();

        await _lock.ReleaseAsync(_chat, run);

        (await RowAsync()).ShouldBe((null, null, null));
    }

    [Test]
    public async Task SavingTheConversationLeavesTheLockAlone()
    {
        await TakeAsync(_member);
        var held = await RowAsync();
        var conversation = (await _conversations.GetByIdAsync(_chat))!;
        conversation.Title = "Renamed";

        await _conversations.UpdateAsync(conversation, _owner, _ => { });
        await _conversations.UpdateAttachmentsAsync(_chat, _owner, (_, _) => { });
        await _conversations.AddMessagesAsync(_chat, [new AIMessage { Role = "assistant", ContentJson = "[]" }]);
        await _conversations.UpdateSessionStateJsonAsync(_chat, (_, _) => "{}");

        (await RowAsync()).ShouldBe(held);
    }

    [Test]
    public async Task SavingAnEarlierReadDoesNotBringAReleasedLockBack()
    {
        Guid run = await TakeAsync(_member);
        var readWhileRunning = (await _conversations.GetByIdAsync(_chat))!;
        await _lock.ReleaseAsync(_chat, run);

        await _conversations.UpdateAsync(readWhileRunning, _owner, _ => { });

        (await RowAsync()).ShouldBe((null, null, null));
    }

    private async Task<Guid> TakeAsync(Guid userKey)
        => (await _lock.TryTakeAsync(_chat, userKey)).LockId!.Value;

    private async Task<(Guid?, Guid?, DateTime?)> RowAsync()
    {
        await using var db = CreateDbContext();
        var row = await db.Conversations.AsNoTracking().SingleAsync(c => c.Id == _chat);
        return (row.ActiveRunLockId, row.ActiveRunUserKey, row.ActiveRunHeartbeatAt);
    }

    private UmbracoAIConversationsDbContext CreateDbContext()
    {
        ConnectionStrings connection = GetRequiredService<IOptionsMonitor<ConnectionStrings>>().CurrentValue;
        var options = new DbContextOptionsBuilder<UmbracoAIConversationsDbContext>();
        UmbracoAIConversationsDbContext.ConfigureProvider(options, connection.ConnectionString, connection.ProviderName);
        return new UmbracoAIConversationsDbContext(options.Options);
    }
}
