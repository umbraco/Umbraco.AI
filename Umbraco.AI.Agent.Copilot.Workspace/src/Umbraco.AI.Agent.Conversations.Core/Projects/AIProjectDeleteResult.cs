namespace Umbraco.AI.Agent.Conversations.Core.Projects;

internal enum AIProjectDeleteResult
{
    Deleted,

    /// <summary>The acting user no longer owns the project, or it's gone.</summary>
    NotOwner,

    /// <summary>It still holds conversations.</summary>
    InUse,
}
