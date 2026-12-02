using Microsoft.Extensions.Logging;

using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Notifications;

namespace Umbraco.AI.Agent.Core.Templates;

/// <summary>
/// Logs each installed agent template's warnings once the application has started.
/// </summary>
/// <remarks>
/// This runs after startup rather than while templates are collected, because the tool and knowledge
/// set collections the checks read may not be complete until then.
/// </remarks>
internal sealed class AIAgentTemplateStartupNotificationHandler
    : INotificationHandler<UmbracoApplicationStartedNotification>
{
    private readonly AIAgentTemplateCollection _templates;
    private readonly IAIAgentTemplateValidator _validator;
    private readonly ILogger<AIAgentTemplateStartupNotificationHandler> _logger;

    public AIAgentTemplateStartupNotificationHandler(
        AIAgentTemplateCollection templates,
        IAIAgentTemplateValidator validator,
        ILogger<AIAgentTemplateStartupNotificationHandler> logger)
    {
        _templates = templates;
        _validator = validator;
        _logger = logger;
    }

    /// <inheritdoc />
    public void Handle(UmbracoApplicationStartedNotification notification)
    {
        foreach (var template in _templates)
        {
            foreach (var warning in _validator.GetWarnings(template))
            {
                _logger.LogWarning(
                    "Agent template {TemplateId} ({TemplateType}): {Warning}",
                    template.Id,
                    template.GetType().FullName,
                    warning);
            }
        }
    }
}
