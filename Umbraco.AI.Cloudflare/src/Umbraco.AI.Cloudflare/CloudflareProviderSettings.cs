using System.ComponentModel.DataAnnotations;
using Umbraco.AI.Core.EditableModels;

namespace Umbraco.AI.Cloudflare;

/// <summary>
/// Settings for the Cloudflare provider.
/// </summary>
public class CloudflareProviderSettings
{
    /// <summary>
    /// The Cloudflare account the Workers AI models run under.
    /// </summary>
    [AIField]
    [Required]
    public string? AccountId { get; set; }

    /// <summary>
    /// The API token for authenticating with Cloudflare.
    /// </summary>
    [AIField(IsSensitive = true)]
    [Required]
    public string? ApiToken { get; set; }

    /// <summary>
    /// Base URL for the Cloudflare API.
    /// </summary>
    [AIField]
    public string? Endpoint { get; set; } = "https://api.cloudflare.com/client/v4";

    /// <summary>
    /// Optional Cloudflare AI Gateway ID. When set, chat and extraction requests are routed through the
    /// gateway (<c>{GatewayEndpoint}/{AccountId}/{GatewayId}/workers-ai</c>) so usage, tokens and cost show up
    /// in the gateway's analytics and logs. Leave empty to call Workers AI directly.
    /// </summary>
    [AIField]
    public string? GatewayId { get; set; }

    /// <summary>
    /// Token for an authenticated gateway, sent as <c>cf-aig-authorization</c>. Only needed when the gateway
    /// has "Authenticated Gateway" turned on.
    /// </summary>
    [AIField(IsSensitive = true)]
    public string? GatewayToken { get; set; }

    /// <summary>
    /// Base URL for Cloudflare AI Gateway.
    /// </summary>
    [AIField]
    public string? GatewayEndpoint { get; set; } = "https://gateway.ai.cloudflare.com/v1";
}
