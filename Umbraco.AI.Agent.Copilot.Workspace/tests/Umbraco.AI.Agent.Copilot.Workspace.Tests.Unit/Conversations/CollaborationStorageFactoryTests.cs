using Moq;

using Shouldly;

using Umbraco.AI.Agent.Conversations.Core;
using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Conversations.Core.Projects;
using Umbraco.AI.Agent.Conversations.Persistence.Conversations;
using Umbraco.AI.Agent.Conversations.Persistence.Projects;
using Umbraco.AI.Core.Contexts.ResourceTypes;
using Umbraco.AI.Core.EditableModels;

using Xunit;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Conversations;

/// <summary>
/// Feature: stored conversations and projects keep who attached each context and resource, and who
/// sent each message, and still read rows written before that was recorded.
/// </summary>
public class CollaborationStorageFactoryTests
{
    private static readonly Guid Owner = Guid.NewGuid();
    private static readonly Guid Member = Guid.NewGuid();
    private static readonly Guid First = Guid.NewGuid();
    private static readonly Guid Second = Guid.NewGuid();
    private static readonly Guid Unattributed = Guid.NewGuid();

    private static readonly string CurrentForm =
        $$"""[{"id":"{{First}}","addedBy":"{{Owner}}"},{"id":"{{Second}}","addedBy":"{{Member}}"},{"id":"{{Unattributed}}"}]""";

    private static readonly string PlainIdForm = $$"""["{{First}}","{{Second}}"]""";

    [Fact]
    public void Conversation_Contexts_AreWrittenWithWhoAddedThem()
        => ConversationFactory().BuildEntity(Attributed(new AIConversation())).Contexts.ShouldBe(CurrentForm);

    [Fact]
    public void Conversation_Contexts_InTheCurrentForm_ReadIdsInOrder()
        => ReadConversation(CurrentForm).ContextIds.ShouldBe([First, Second, Unattributed]);

    [Fact]
    public void Conversation_Contexts_InTheCurrentForm_ReadWhoAddedThem()
        => ReadConversation(CurrentForm).ContextAddedBy.ShouldBe(
            new Dictionary<Guid, Guid> { [First] = Owner, [Second] = Member }, ignoreOrder: true);

    [Fact]
    public void Conversation_Contexts_InThePlainIdForm_ReadIdsInOrder()
        => ReadConversation(PlainIdForm).ContextIds.ShouldBe([First, Second]);

    [Fact]
    public void Conversation_Contexts_InThePlainIdForm_ReadNoContributors()
        => ReadConversation(PlainIdForm).ContextAddedBy.ShouldBeEmpty();

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("{}")]
    public void Conversation_Contexts_Unreadable_ReadAsNone(string? stored)
        => ReadConversation(stored).ContextIds.ShouldBeEmpty();

    [Fact]
    public void Conversation_Contexts_EmptyList_IsStoredAsNull()
        => ConversationFactory().BuildEntity(new AIConversation()).Contexts.ShouldBeNull();

    [Fact]
    public void Conversation_Resource_KeepsWhoAddedIt()
    {
        var factory = ConversationFactory();
        var entity = factory.BuildResourceEntity(Resource(), Guid.NewGuid());

        factory.BuildDomain(new AIConversationEntity(), [entity]).Resources.Single().AddedByUserKey.ShouldBe(Member);
    }

    [Fact]
    public void Project_Contexts_AreWrittenWithWhoAddedThem()
        => ProjectFactory().BuildEntity(Attributed(new AIProject())).Contexts.ShouldBe(CurrentForm);

    [Fact]
    public void Project_Contexts_InTheCurrentForm_ReadWhoAddedThem()
        => ReadProject(CurrentForm).ContextAddedBy.ShouldBe(
            new Dictionary<Guid, Guid> { [First] = Owner, [Second] = Member }, ignoreOrder: true);

    [Fact]
    public void Project_Contexts_InThePlainIdForm_ReadIdsInOrder()
        => ReadProject(PlainIdForm).ContextIds.ShouldBe([First, Second]);

    [Fact]
    public void Project_Resource_KeepsWhoAddedIt()
    {
        var factory = ProjectFactory();
        var entity = factory.BuildResourceEntity(Resource(), Guid.NewGuid());

        factory.BuildDomain(new AIProjectEntity(), [entity]).Resources.Single().AddedByUserKey.ShouldBe(Member);
    }

    [Fact]
    public void Message_KeepsItsSender()
    {
        var entity = AIMessageEntityFactory.BuildEntity(
            new AIMessage { Role = "user", SenderUserKey = Member }, Guid.NewGuid(), 0, DateTime.UtcNow);

        AIMessageEntityFactory.BuildDomain(entity).SenderUserKey.ShouldBe(Member);
    }

    private static AIAttachedResource Resource()
        => new() { Id = Guid.NewGuid(), ResourceTypeId = "text", AddedByUserKey = Member };

    private static AIConversation Attributed(AIConversation conversation)
    {
        conversation.ContextIds = [First, Second, Unattributed];
        conversation.ContextAddedBy = new Dictionary<Guid, Guid> { [First] = Owner, [Second] = Member };
        return conversation;
    }

    private static AIProject Attributed(AIProject project)
    {
        project.ContextIds = [First, Second, Unattributed];
        project.ContextAddedBy = new Dictionary<Guid, Guid> { [First] = Owner, [Second] = Member };
        return project;
    }

    private static AIConversationEntityFactory ConversationFactory()
        => new(Mock.Of<IAIEditableModelSerializer>(), new AIContextResourceTypeCollection(() => []));

    private static AIProjectFactory ProjectFactory()
        => new(Mock.Of<IAIEditableModelSerializer>(), new AIContextResourceTypeCollection(() => []));

    private static AIConversation ReadConversation(string? contexts)
        => ConversationFactory().BuildDomain(new AIConversationEntity { Contexts = contexts }, []);

    private static AIProject ReadProject(string? contexts)
        => ProjectFactory().BuildDomain(new AIProjectEntity { Contexts = contexts }, []);
}
