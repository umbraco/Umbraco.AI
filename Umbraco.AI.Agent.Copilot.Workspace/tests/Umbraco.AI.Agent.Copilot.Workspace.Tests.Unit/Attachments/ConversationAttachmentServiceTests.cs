using Moq;

using Shouldly;

using Umbraco.AI.Agent.Conversations.Core;
using Umbraco.AI.Agent.Conversations.Core.Access;
using Umbraco.AI.Agent.Conversations.Core.Attachments;
using Umbraco.AI.Agent.Conversations.Core.Conversations;

using Xunit;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Attachments;

/// <summary>
/// Feature: members attach to a shared chat, and a chat only goes into a project its owner can use.
/// </summary>
public class ConversationAttachmentServiceTests
{
    private readonly AttachmentServiceFixture _fixture = new();

    [Fact]
    public async Task Member_AddingAContext_IsRecordedAsTheirs()
    {
        AIConversation result = await Attach(_fixture.OwnersContext, _fixture.UsableContext);

        result.ContextAddedBy[_fixture.UsableContext].ShouldBe(_fixture.Member);
    }

    [Fact]
    public async Task Member_AddingAContext_ChangesNothingElse()
    {
        AIConversation result = await Attach(_fixture.OwnersContext, _fixture.UsableContext);

        result.Title.ShouldBe("Stored title");
    }

    [Fact]
    public Task Member_AddingAContextTheyCannotUse_IsRefused()
        => Should.ThrowAsync<AIAttachmentForbiddenException>(() => Attach(_fixture.OwnersContext, Guid.NewGuid()));

    [Fact]
    public Task Member_RemovingTheOwnersContext_IsRefused()
        => Should.ThrowAsync<AIAttachmentForbiddenException>(() => Attach());

    [Fact]
    public async Task Member_SavingAListThatMissesAConcurrentAddition_IsRefused()
    {
        // The owner adds a context after the member's service has read the chat, before it writes.
        _fixture.Conversations
            .Setup(r => r.GetByIdAsync(_fixture.ConversationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() =>
            {
                var read = new AIConversation
                {
                    Id = _fixture.ConversationId,
                    UserKey = _fixture.Owner,
                    ContextIds = _fixture.StoredContexts.ToList(),
                };
                _fixture.StoredContexts.Add(Guid.NewGuid());
                return read;
            });

        await Should.ThrowAsync<AIAttachmentForbiddenException>(() => Attach(_fixture.OwnersContext));
    }

    [Fact]
    public async Task Owner_AddingAContext_IsNotCheckedAgainstContextAccess()
    {
        _fixture.Acting = _fixture.Owner;

        AIConversation result = await Attach(Guid.NewGuid());

        result.ContextIds.Count.ShouldBe(1);
    }

    [Fact]
    public async Task SomeoneWithoutAccess_GetsNotFound()
    {
        _fixture.Acting = Guid.NewGuid();

        var exception = await Should.ThrowAsync<InvalidOperationException>(() => Attach(_fixture.OwnersContext));

        exception.Message.ShouldContain("not found");
    }

    [Fact]
    public async Task Owner_Update_AttributesNewContextsToThem()
    {
        _fixture.Acting = _fixture.Owner;
        AIConversation update = Update(projectId: null);
        update.ContextIds = [_fixture.UsableContext];
        update.ContextAddedBy[_fixture.UsableContext] = _fixture.Member;

        await _fixture.ConversationService.UpdateConversationAsync(update);

        _fixture.Saved!.ContextAddedBy[_fixture.UsableContext].ShouldBe(_fixture.Owner);
    }

    [Fact]
    public async Task Create_AttributesAttachmentsToTheCreator()
    {
        await _fixture.ConversationService.CreateConversationAsync(new AIConversation
        {
            ContextIds = [_fixture.UsableContext],
            ContextAddedBy = new Dictionary<Guid, Guid> { [_fixture.UsableContext] = _fixture.Owner },
        });

        _fixture.Saved!.ContextAddedBy[_fixture.UsableContext].ShouldBe(_fixture.Member);
    }

    [Fact]
    public async Task Create_InAProjectTheUserCollaboratesOn_IsAllowed()
    {
        await _fixture.ConversationService.CreateConversationAsync(new AIConversation { ProjectId = _fixture.ProjectId });

        _fixture.Saved!.ProjectId.ShouldBe(_fixture.ProjectId);
    }

    [Theory]
    [InlineData(AIConversationAccessLevel.None)]
    [InlineData(AIConversationAccessLevel.Viewer)]
    public async Task Create_InAProjectTheUserCannotUse_IsRefused(AIConversationAccessLevel access)
    {
        _fixture.MemberProjectAccess = access;

        await Should.ThrowAsync<AIProjectUnavailableException>(() =>
            _fixture.ConversationService.CreateConversationAsync(new AIConversation { ProjectId = _fixture.ProjectId }));
    }

    [Fact]
    public Task Create_InAProjectThatDoesNotExist_IsRefusedTheSameWay()
        => Should.ThrowAsync<AIProjectUnavailableException>(() =>
            _fixture.ConversationService.CreateConversationAsync(new AIConversation { ProjectId = Guid.NewGuid() }));

    [Fact]
    public async Task Update_MovingIntoAProjectTheOwnerCannotUse_IsRefused()
    {
        _fixture.Acting = _fixture.Owner;

        await Should.ThrowAsync<AIProjectUnavailableException>(
            () => _fixture.ConversationService.UpdateConversationAsync(Update(Guid.NewGuid())));
    }

    [Fact]
    public async Task Update_KeepingAProjectTheOwnerLostAccessTo_IsSaved()
    {
        _fixture.Acting = _fixture.Owner;
        _fixture.StoredProjectId = Guid.NewGuid();

        await _fixture.ConversationService.UpdateConversationAsync(Update(_fixture.StoredProjectId));

        _fixture.Saved!.ProjectId.ShouldBe(_fixture.StoredProjectId);
    }

    [Fact]
    public async Task Update_ClearingTheProject_IsSaved()
    {
        _fixture.Acting = _fixture.Owner;
        _fixture.StoredProjectId = Guid.NewGuid();

        await _fixture.ConversationService.UpdateConversationAsync(Update(projectId: null));

        _fixture.Saved!.ProjectId.ShouldBeNull();
    }

    [Fact]
    public async Task Member_AddingAResource_IsRecordedAsTheirs()
    {
        var resource = new AIAttachedResource { ResourceTypeId = AttachmentServiceFixture.ResourceTypeId, Name = "Notes" };

        var result = await _fixture.ConversationService.UpdateConversationAttachmentsAsync(
            _fixture.ConversationId, [_fixture.OwnersContext], [resource]);

        result.Resources.Single().AddedByUserKey.ShouldBe(_fixture.Member);
    }

    [Fact]
    public async Task Owner_UpdateOvertakenByAChangeOfOwner_IsRefused()
    {
        _fixture.Acting = _fixture.Owner;
        _fixture.StoredOwnerAtWrite = _fixture.Member;

        await Should.ThrowAsync<InvalidOperationException>(
            () => _fixture.ConversationService.UpdateConversationAsync(Update(projectId: null)));

        _fixture.Saved.ShouldBeNull();
    }

    private AIConversation Update(Guid? projectId) => new()
    {
        Id = _fixture.ConversationId,
        ProjectId = projectId,
        ContextIds = [_fixture.OwnersContext],
    };

    private Task<AIConversation> Attach(params Guid[] contextIds)
        => _fixture.ConversationService.UpdateConversationAttachmentsAsync(_fixture.ConversationId, contextIds, []);
}
