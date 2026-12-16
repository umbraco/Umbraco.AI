export default {
    uaiFields: {
        cloudflareAccountIdLabel: "Account ID",
        cloudflareAccountIdDescription: "Your Cloudflare account ID. Find it in the Cloudflare dashboard.",
        cloudflareApiTokenLabel: "API Token",
        cloudflareApiTokenDescription: "A Cloudflare API token with Workers AI permissions.",
        cloudflareEndpointLabel: "Endpoint",
        cloudflareEndpointDescription: "The Cloudflare API endpoint. Leave as default unless using a proxy.",
        cloudflareGatewayIdLabel: "AI Gateway ID",
        cloudflareGatewayIdDescription: "Optional. The ID of a Cloudflare AI Gateway. When set, chat and extraction requests go through the gateway so usage and cost appear in its analytics. Leave empty to call Workers AI directly.",
        cloudflareGatewayTokenLabel: "AI Gateway Token",
        cloudflareGatewayTokenDescription: "Optional. The authentication token for the gateway, needed only when Authenticated Gateway is turned on.",
        cloudflareGatewayEndpointLabel: "AI Gateway Endpoint",
        cloudflareGatewayEndpointDescription: "The Cloudflare AI Gateway endpoint. Leave as default unless using a proxy.",
    },
};
