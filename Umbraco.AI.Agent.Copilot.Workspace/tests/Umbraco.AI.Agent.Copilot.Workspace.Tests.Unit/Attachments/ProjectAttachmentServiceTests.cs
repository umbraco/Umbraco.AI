using Moq;

using Shouldly;

using Umbraco.AI.Agent.Conversations.Core;
using Umbraco.AI.Agent.Conversations.Core.Access;
using Umbraco.AI.Agent.Conversations.Core.Attachments;
using Umbraco.AI.Agent.Conversations.Core.Projects;

using Xunit;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Attachments;

/// <summary>
/// Feature: a project's members change its contexts and resources only; the rest stays with the owner.
/// </summary>
public class ProjectAttachmentServiceTests
{
    private readonly AttachmentServiceFixture _fixture = new();

    [Fact]
    public async Task Member_AddingAContext_IsRecordedAsTheirs()
    {
        AIProject result = await Attach(_fixture.OwnersContext, _fixture.UsableContext);

        result.ContextAddedBy[_fixture.UsableContext].ShouldBe(_fixture.Member);
    }

    [Fact]
    public async Task Member_AddingAContext_LeavesTheInstructionsAlone()
    {
        AIProject result = await Attach(_fixture.OwnersContext, _fixture.UsableContext);

        result.Instructions.ShouldBe("Stored instructions");
    }

    [Fact]
    public Task Member_RemovingTheOwnersContext_IsRefused()
        => Should.ThrowAsync<AIAttachmentForbiddenException>(() => Attach());

    [Fact]
    public Task Member_AddingAContextTheyCannotUse_IsRefused()
        => Should.ThrowAsync<AIAttachmentForbiddenException>(() => Attach(_fixture.OwnersContext, Guid.NewGuid()));

    [Fact]
    public async Task Owner_RemovingAContext_IsAllowed()
    {
        _fixture.Acting = _fixture.Owner;

        AIProject result = await Attach();

        result.ContextIds.ShouldBeEmpty();
    }

    [Fact]
    public async Task AViewer_GetsNotFound()
    {
        _fixture.MemberProjectAccess = AIConversationAccessLevel.Viewer;

        var exception = await Should.ThrowAsync<InvalidOperationException>(() => Attach(_fixture.OwnersContext));

        exception.Message.ShouldContain("not found");
    }

    [Fact]
    public async Task Member_SavingTheProject_IsStillRefused()
    {
        await Should.ThrowAsync<InvalidOperationException>(() => _fixture.ProjectService.SaveProjectAsync(
            new AIProject { Id = _fixture.ProjectId, Name = "Taken", Instructions = "Mine" }));

        _fixture.SavedProject.ShouldBeNull();
    }

    [Fact]
    public async Task Save_AttributesNewContextsToTheCaller()
    {
        _fixture.Acting = _fixture.Owner;

        await _fixture.ProjectService.SaveProjectAsync(new AIProject
        {
            Id = _fixture.ProjectId,
            Name = "P",
            ContextIds = [_fixture.UsableContext],
            ContextAddedBy = new Dictionary<Guid, Guid> { [_fixture.UsableContext] = _fixture.Member },
        });

        _fixture.SavedProject!.ContextAddedBy[_fixture.UsableContext].ShouldBe(_fixture.Owner);
    }

    [Fact]
    public async Task Member_AddingAResource_IsRecordedAsTheirs()
    {
        var resource = new AIAttachedResource { ResourceTypeId = AttachmentServiceFixture.ResourceTypeId, Name = "Notes" };

        var result = await _fixture.ProjectService.UpdateProjectAttachmentsAsync(
            _fixture.ProjectId, [_fixture.OwnersContext], [resource]);

        result.Resources.Single().AddedByUserKey.ShouldBe(_fixture.Member);
    }

    [Fact]
    public async Task Member_SavingAttachments_HasTheirAccessRecheckedAtTheWrite()
    {
        await Attach(_fixture.OwnersContext);

        _fixture.Projects.Verify(r => r.UpdateAttachmentsAsync(
            _fixture.ProjectId, _fixture.Member, It.IsAny<Action<AIProject>>(), It.IsAny<CancellationToken>()));
    }

    private Task<AIProject> Attach(params Guid[] contextIds)
        => _fixture.ProjectService.UpdateProjectAttachmentsAsync(_fixture.ProjectId, contextIds, []);
}
