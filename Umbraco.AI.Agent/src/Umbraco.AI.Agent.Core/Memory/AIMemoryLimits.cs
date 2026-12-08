namespace Umbraco.AI.Agent.Core.Memory;

/// <summary>
/// The fixed limits on memory.
/// </summary>
internal static class AIMemoryLimits
{
    public const int MaxTextLength = 300;

    public const int MaxAboutYou = 30;

    public const int MaxPerSpace = 50;

    public const int MaxReplaces = 10;

    /// <summary>
    /// Days a held, replaced or forgotten memory is kept, counted from <see cref="AIMemory.DateModified"/>.
    /// </summary>
    public const int RetentionDays = 7;

    /// <summary>
    /// Gets how many active memories a space of this type holds.
    /// </summary>
    public static int MaxActiveIn(string spaceType)
        => spaceType == AIMemorySpaceTypes.User ? MaxAboutYou : MaxPerSpace;
}
