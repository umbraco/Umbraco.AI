using System.Net;
using System.Text.RegularExpressions;

using Microsoft.Extensions.Logging;

using Umbraco.Cms.Core.Hosting;
using Umbraco.Cms.Core.IO;
using Umbraco.Cms.Core.Mail;
using Umbraco.Cms.Core.Models.Email;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Services;

namespace Umbraco.AI.Agent.Copilot.Workspace.Core.Sharing;

/// <summary>
/// Emails the person a conversation or project was just shared with, via core's <see cref="IEmailSender"/>
/// pipeline, with a link into the Workspace section.
/// </summary>
internal abstract partial class AIShareInviteNotificationHandlerBase
{
    private readonly IUserService _userService;
    private readonly IEmailSender _emailSender;
    private readonly IHostingEnvironment _hostingEnvironment;
    private readonly IIOHelper _ioHelper;
    private readonly ILogger _logger;

    protected AIShareInviteNotificationHandlerBase(
        IUserService userService,
        IEmailSender emailSender,
        IHostingEnvironment hostingEnvironment,
        IIOHelper ioHelper,
        ILogger logger)
    {
        _userService = userService;
        _emailSender = emailSender;
        _hostingEnvironment = hostingEnvironment;
        _ioHelper = ioHelper;
        _logger = logger;
    }

    /// <summary>Sends the invite. Never throws.</summary>
    protected async Task SendInviteAsync(AIShareInvite invite)
    {
        // The whole body is wrapped, not just the send: the share services publish inside their
        // per-recipient loop, so anything thrown here would fail an already saved share and skip the rest.
        try
        {
            IUser? recipient = await _userService.GetAsync(invite.RecipientUserKey);
            if (recipient is null || string.IsNullOrWhiteSpace(recipient.Email))
            {
                _logger.LogWarning(
                    "Could not send a share-notification email for {ItemKind} {ItemId}: recipient user "
                    + "{RecipientUserKey} was not found or has no email address.",
                    invite.ItemKind,
                    invite.ItemId,
                    invite.RecipientUserKey);
                return;
            }

            IUser? sharer = await _userService.GetAsync(invite.SharedByUserKey);
            var sharerName = ToSingleLine(sharer?.Name);
            if (sharerName.Length == 0)
            {
                sharerName = "A colleague";
            }

            var body = BuildEmailBody(
                invite,
                GetFirstNameOrFallback(recipient.Name),
                sharerName,
                BuildUrl(invite.ItemKind, invite.ItemId));

            var message = new EmailMessage(
                from: null, // Umbraco's own sending pipeline fills in the configured SMTP from-address.
                to: recipient.Email,
                subject: $"{sharerName} {invite.SubjectPhrase}",
                body: body,
                isBodyHtml: true);

            // enableNotification stays false, as for core's content-change alerts: only core's "required"
            // security emails set it.
            await _emailSender.SendAsync(message, invite.EmailType);
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Failed to send a share-notification email for {ItemKind} {ItemId} to user {RecipientUserKey}.",
                invite.ItemKind,
                invite.ItemId,
                invite.RecipientUserKey);
        }
    }

    // A name goes into the subject, so line breaks and other control characters become spaces.
    private static string ToSingleLine(string? value)
        => LineBreaksAndControlCharacters().Replace(value ?? string.Empty, " ").Trim();

    [GeneratedRegex(@"[\p{Cc}\p{Zl}\p{Zp}]+")]
    private static partial Regex LineBreaksAndControlCharacters();

    private static string GetFirstNameOrFallback(string? fullName)
    {
        if (string.IsNullOrWhiteSpace(fullName))
        {
            return "there";
        }

        var firstSpace = fullName.IndexOf(' ');
        return firstSpace > 0 ? fullName[..firstSpace] : fullName;
    }

    /// <summary>
    /// Builds a best-effort backoffice deep link, matching the frontend's own <c>paths.ts</c>:
    /// <c>/section/{sectionPathname}/{itemKind}/{id}</c>, prefixed with the resolved Umbraco backoffice
    /// path. Uses the section pathname, not the section alias.
    /// </summary>
    private string BuildUrl(string itemKind, Guid itemId)
    {
        var umbracoPath = _ioHelper.ResolveUrl(Umbraco.Cms.Core.Constants.System.DefaultUmbracoPath).TrimEnd('/');
        var relativePath =
            $"{umbracoPath}/section/{CopilotWorkspaceConstants.Sections.CopilotWorkspacePathname}/{itemKind}/{Uri.EscapeDataString(itemId.ToString())}";

        if (_hostingEnvironment.ApplicationMainUrl is { } baseUrl)
        {
            return new Uri(baseUrl, relativePath).ToString();
        }

        _logger.LogWarning(
            "Could not resolve the application's base URL while building a share-notification email link "
            + "for {ItemKind} {ItemId}; falling back to a relative link.",
            itemKind,
            itemId);
        return relativePath;
    }

    /// <summary>
    /// The shell of core's own HTML notification emails (see <c>mailBodyHtml</c> in core's <c>en.xml</c>).
    /// Names, the item name and the link are HTML-encoded.
    /// </summary>
    private static string BuildEmailBody(AIShareInvite invite, string greetingName, string sharerName, string url)
    {
        var encodedGreetingName = WebUtility.HtmlEncode(greetingName);
        var encodedSharerName = WebUtility.HtmlEncode(sharerName);
        var encodedItemName = WebUtility.HtmlEncode(invite.ItemName);
        var encodedUrl = WebUtility.HtmlEncode(url);

        return $$"""
            <table width="100%" bgcolor="#1d1333" style="background:#1d1333; margin:0; padding:0; border-collapse:collapse;">
              <tr>
                <td align="center" style="padding: 36px 20px;">
                  <table width="560" style="max-width: 560px; width: 560px; margin: 0 auto; background: #FFFFFF; border-radius: 5px;">
                    <tr>
                      <td style="padding: 40px; font-family: sans-serif; font-size: 14px; line-height: 22px; color: #392F54;">
                        <h1 style="color: #392F54; font-family: sans-serif; font-weight: bold; line-height: 1.4; font-size: 24px; text-align: left; margin: 0 0 24px;">Hi {{encodedGreetingName}},</h1>
                        <p style="margin: 0 0 16px;"><strong>{{encodedSharerName}}</strong> {{invite.LeadPhrase}}:</p>
                        <p style="margin: 0 0 24px; font-size: 16px; font-weight: bold;">"{{encodedItemName}}"</p>
                        <table style="margin: 0 0 28px;">
                          <tr>
                            <td style="border-radius: 5px; text-align: center; background: #35C786;" align="center" bgcolor="#35C786">
                              <a href="{{encodedUrl}}" target="_blank" rel="noopener" style="color: #FFFFFF; text-decoration: none; border-radius: 5px; font-family: sans-serif; font-size: 14px; font-weight: bold; display: inline-block; background: #35C786; margin: 0; padding: 12px 30px; border: 1px solid #35c786;">{{invite.ButtonLabel}}</a>
                            </td>
                          </tr>
                        </table>
                        <p style="margin: 0 0 28px; font-size: 13px; color: #6b6279;">{{invite.Footnote}}</p>
                        <p style="margin: 0;">Have a nice day!<br><br>Cheers from the Umbraco robot</p>
                      </td>
                    </tr>
                  </table>
                </td>
              </tr>
            </table>
            """;
    }
}
