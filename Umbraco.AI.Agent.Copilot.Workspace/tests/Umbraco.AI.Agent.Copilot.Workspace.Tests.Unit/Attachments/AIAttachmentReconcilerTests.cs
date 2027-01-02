using System.Text.Json;

using Shouldly;

using Umbraco.AI.Agent.Conversations.Core;
using Umbraco.AI.Agent.Conversations.Core.Attachments;

using Xunit;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Attachments;

/// <summary>
/// Feature: who added each attachment is decided by the server, and only the owner can remove or change
/// what someone else added.
/// </summary>
public class AIAttachmentReconcilerTests
{
    private static readonly Guid Owner = Guid.NewGuid();
    private static readonly Guid Member = Guid.NewGuid();
    private static readonly Guid Other = Guid.NewGuid();

    // Contexts

    [Fact]
    public void NewContext_IsAttributedToTheCaller()
    {
        var id = Guid.NewGuid();

        AIAttachmentSet result = Reconcile(Set(), Set([id]), Member, Vetted(id));

        result.ContextAddedBy[id].ShouldBe(Member);
    }

    [Fact]
    public void NewContext_IgnoresTheAttributionTheCallerClaims()
    {
        var id = Guid.NewGuid();

        AIAttachmentSet result = Reconcile(Set(), Set([id], new() { [id] = Other }), Owner);

        result.ContextAddedBy[id].ShouldBe(Owner);
    }

    [Fact]
    public void KeptContext_KeepsItsStoredContributorWhateverTheCallerClaims()
    {
        var id = Guid.NewGuid();

        AIAttachmentSet result = Reconcile(Set([id], new() { [id] = Member }), Set([id], new() { [id] = Owner }), Owner);

        result.ContextAddedBy[id].ShouldBe(Member);
    }

    [Fact]
    public void LegacyContext_StaysUnattributed()
    {
        var id = Guid.NewGuid();

        AIAttachmentSet result = Reconcile(Set([id]), Set([id], new() { [id] = Member }), Member);

        result.ContextAddedBy.ShouldBeEmpty();
    }

    [Fact]
    public void DuplicateContexts_AreStoredOnce()
    {
        var id = Guid.NewGuid();

        AIAttachmentSet result = Reconcile(Set(), Set([id, id]), Owner);

        result.ContextIds.ShouldBe([id]);
    }

    [Fact]
    public void Member_RemovesTheirOwnContext()
    {
        var id = Guid.NewGuid();

        AIAttachmentSet result = Reconcile(Set([id], new() { [id] = Member }), Set(), Member);

        result.ContextIds.ShouldBeEmpty();
    }

    [Fact]
    public void Member_CannotRemoveSomeoneElsesContext()
    {
        var id = Guid.NewGuid();

        Should.Throw<AIAttachmentForbiddenException>(() => Reconcile(Set([id], new() { [id] = Other }), Set(), Member));
    }

    [Fact]
    public void Member_CannotRemoveALegacyContext()
    {
        var id = Guid.NewGuid();

        Should.Throw<AIAttachmentForbiddenException>(() => Reconcile(Set([id]), Set(), Member));
    }

    [Fact]
    public void Owner_RemovesAnyContext()
    {
        Guid legacy = Guid.NewGuid(), members = Guid.NewGuid();

        AIAttachmentSet result = Reconcile(Set([legacy, members], new() { [members] = Member }), Set(), Owner);

        result.ContextIds.ShouldBeEmpty();
    }

    [Fact]
    public void Member_CannotAddAContextThatWasNotChecked()
        => Should.Throw<AIAttachmentForbiddenException>(() => Reconcile(Set(), Set([Guid.NewGuid()]), Member));

    // Resources

    [Fact]
    public void NewResource_IsAttributedToTheCallerWhateverTheyClaim()
    {
        AIAttachedResource added = Resource(addedBy: Other);

        AIAttachmentSet result = Reconcile(Set(), Set(resources: [added]), Owner);

        result.Resources.Single().AddedByUserKey.ShouldBe(Owner);
    }

    [Fact]
    public void NewResourceFromAMember_GetsAServerId()
    {
        AIAttachedResource added = Resource();
        Guid claimed = added.Id;

        AIAttachmentSet result = Reconcile(Set(), Set(resources: [added]), Member, Vetted(added));

        result.Resources.Single().Id.ShouldNotBe(claimed);
    }

    [Fact]
    public void KeptResource_KeepsItsStoredContributorWhateverTheCallerClaims()
    {
        AIAttachedResource stored = Resource(addedBy: Member);

        AIAttachmentSet result = Reconcile(
            Set(resources: [stored]), Set(resources: [Copy(stored, addedBy: Owner)]), Owner);

        result.Resources.Single().AddedByUserKey.ShouldBe(Member);
    }

    [Fact]
    public void DuplicateResources_AreStoredOnce()
    {
        AIAttachedResource stored = Resource(addedBy: Other);

        AIAttachmentSet result = Reconcile(
            Set(resources: [stored]), Set(resources: [Copy(stored), Copy(stored, name: "Changed")]), Member);

        result.Resources.Single().Name.ShouldBe("Notes");
    }

    [Fact]
    public void Member_RemovesTheirOwnResource()
    {
        AIAttachmentSet result = Reconcile(Set(resources: [Resource(addedBy: Member)]), Set(), Member);

        result.Resources.ShouldBeEmpty();
    }

    [Fact]
    public void Member_CannotRemoveSomeoneElsesResource()
        => Should.Throw<AIAttachmentForbiddenException>(
            () => Reconcile(Set(resources: [Resource(addedBy: Other)]), Set(), Member));

    [Fact]
    public void Member_CannotRemoveALegacyResource()
        => Should.Throw<AIAttachmentForbiddenException>(() => Reconcile(Set(resources: [Resource()]), Set(), Member));

    [Fact]
    public void Owner_RemovesAnyResource()
    {
        AIAttachmentSet result = Reconcile(Set(resources: [Resource(), Resource(addedBy: Member)]), Set(), Owner);

        result.Resources.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("name")]
    [InlineData("description")]
    [InlineData("settings")]
    [InlineData("type")]
    [InlineData("injectionMode")]
    public void Member_CannotChangeSomeoneElsesResource(string field)
    {
        AIAttachedResource stored = Resource(addedBy: Other);
        AIAttachedResource changed = Copy(stored);
        switch (field)
        {
            case "name": changed.Name = "Changed"; break;
            case "description": changed.Description = "Changed"; break;
            case "settings": changed.Settings = Json("""{"content":"changed"}"""); break;
            case "type": changed.ResourceTypeId = "brand-voice"; break;
            default: changed.InjectionMode = Umbraco.AI.Core.Contexts.AIContextResourceInjectionMode.OnDemand; break;
        }

        Should.Throw<AIAttachmentForbiddenException>(
            () => Reconcile(Set(resources: [stored]), Set(resources: [changed]), Member, Vetted(changed)));
    }

    [Fact]
    public void Member_ResendingSomeoneElsesResourceWithANewPosition_KeepsTheStoredRecord()
    {
        AIAttachedResource stored = Resource(addedBy: Other);
        stored.SortOrder = 3;
        AIAttachedResource resent = Copy(stored);
        resent.SortOrder = 0;
        resent.Description = string.Empty;

        AIAttachmentSet result = Reconcile(Set(resources: [stored]), Set(resources: [resent]), Member);

        result.Resources.Single().ShouldBeSameAs(stored);
    }

    [Fact]
    public void Member_RenamesTheirOwnResource()
    {
        AIAttachedResource stored = Resource(addedBy: Member);

        AIAttachmentSet result = Reconcile(
            Set(resources: [stored]), Set(resources: [Copy(stored, name: "Changed")]), Member);

        result.Resources.Single().Name.ShouldBe("Changed");
    }

    [Fact]
    public void Member_CannotRetargetTheirOwnResourceWithoutACheck()
    {
        AIAttachedResource stored = Resource(addedBy: Member);
        AIAttachedResource changed = Copy(stored);
        changed.Settings = Json("""{"content":"changed"}""");

        Should.Throw<AIAttachmentForbiddenException>(
            () => Reconcile(Set(resources: [stored]), Set(resources: [changed]), Member));
    }

    // What the owner adds or repoints can change under them between the check and the write.
    [Fact]
    public void Owner_AddingSomethingUnchecked_IsRefused()
        => Should.Throw<AIAttachmentForbiddenException>(
            () => Reconcile(Set(), Set(resources: [Resource()]), Owner, new AIVettedAttachments()));

    [Fact]
    public void Owner_RetargetingAResourceUnchecked_IsRefused()
    {
        AIAttachedResource stored = Resource(addedBy: Owner);
        AIAttachedResource changed = Copy(stored);
        changed.Settings = Json("""{"content":"changed"}""");

        Should.Throw<AIAttachmentForbiddenException>(
            () => Reconcile(Set(resources: [stored]), Set(resources: [changed]), Owner, new AIVettedAttachments()));
    }

    private static AIAttachmentSet Reconcile(
        AIAttachmentSet stored, AIAttachmentSet requested, Guid acting, AIVettedAttachments? vetted = null)
        => AIAttachmentReconciler.Reconcile(
            stored, requested, acting, Owner, vetted ?? (acting == Owner ? Everything(requested) : null));

    // The owner's checked items. A test about an unchecked one passes its own.
    private static AIVettedAttachments Everything(AIAttachmentSet requested)
    {
        var vetted = new AIVettedAttachments();
        vetted.ContextIds.UnionWith(requested.ContextIds);
        vetted.Resources.UnionWith(requested.Resources);
        return vetted;
    }

    private static AIAttachmentSet Set(
        Guid[]? ids = null,
        Dictionary<Guid, Guid>? addedBy = null,
        AIAttachedResource[]? resources = null)
        => new(ids ?? [], addedBy ?? [], resources ?? []);

    private static AIVettedAttachments Vetted(Guid contextId)
    {
        var vetted = new AIVettedAttachments();
        vetted.ContextIds.Add(contextId);
        return vetted;
    }

    private static AIVettedAttachments Vetted(AIAttachedResource resource)
    {
        var vetted = new AIVettedAttachments();
        vetted.Resources.Add(resource);
        return vetted;
    }

    private static JsonElement Json(string json) => JsonDocument.Parse(json).RootElement.Clone();

    private static AIAttachedResource Resource(Guid? addedBy = null) => new()
    {
        Id = Guid.NewGuid(),
        ResourceTypeId = "text",
        Name = "Notes",
        Settings = Json("""{"content":"a"}"""),
        AddedByUserKey = addedBy,
    };

    private static AIAttachedResource Copy(AIAttachedResource source, string? name = null, Guid? addedBy = null) => new()
    {
        Id = source.Id,
        ResourceTypeId = source.ResourceTypeId,
        Name = name ?? source.Name,
        Description = source.Description,
        SortOrder = source.SortOrder,
        Settings = source.Settings,
        InjectionMode = source.InjectionMode,
        AddedByUserKey = addedBy,
    };
}
