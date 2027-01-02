namespace Umbraco.AI.Agent.Conversations.Core.Attachments;

/// <summary>
/// Thrown when the acting user may not make an attachment change: removing or changing something another
/// user added without being the owner, or adding something they can't use.
/// </summary>
internal sealed class AIAttachmentForbiddenException : InvalidOperationException
{
    public AIAttachmentForbiddenException(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }

    public static AIAttachmentForbiddenException NotTheirs()
        => new("Only the owner can remove or change an attachment someone else added.");

    public static AIAttachmentForbiddenException NotUsable(Exception? innerException = null)
        => new("You can't add an attachment you don't have access to.", innerException);
}
