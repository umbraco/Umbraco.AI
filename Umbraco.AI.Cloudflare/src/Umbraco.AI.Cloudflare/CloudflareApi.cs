using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace Umbraco.AI.Cloudflare;

/// <summary>
/// Request building and error reporting shared by the extraction client and the connection check, so the
/// URL escaping, auth header and "never put the token in a message" rules live in one place.
/// </summary>
internal static class CloudflareApi
{
    private const string DefaultEndpoint = "https://api.cloudflare.com/client/v4";
    private const string DefaultGatewayEndpoint = "https://gateway.ai.cloudflare.com/v1";
    private const int MaxFallbackBodyLength = 500;

    /// <summary>
    /// Throws when a required setting is missing, or the token couldn't be sent as a header value.
    /// </summary>
    public static void ValidateSettings(CloudflareProviderSettings settings)
    {
        if (string.IsNullOrWhiteSpace(settings.AccountId))
        {
            throw new InvalidOperationException("Cloudflare account ID is required.");
        }

        if (string.IsNullOrWhiteSpace(settings.ApiToken))
        {
            throw new InvalidOperationException("Cloudflare API token is required.");
        }

        // Rejected here with a fixed message: a header-format failure further down would quote the value.
        if (settings.ApiToken.Any(c => char.IsControl(c) || char.IsWhiteSpace(c)))
        {
            throw new InvalidOperationException("Cloudflare API token contains invalid characters.");
        }

        if (UsesGateway(settings)
            && !string.IsNullOrWhiteSpace(settings.GatewayToken)
            && settings.GatewayToken.Any(c => char.IsControl(c) || char.IsWhiteSpace(c)))
        {
            throw new InvalidOperationException("Cloudflare AI Gateway token contains invalid characters.");
        }
    }

    /// <summary>
    /// Builds <c>{Endpoint}/accounts/{AccountId}/{path}</c>. The account ID is escaped, so a value such as
    /// <c>a/b</c> can't change which route is called.
    /// </summary>
    public static Uri BuildAccountUri(CloudflareProviderSettings settings, string path)
    {
        var endpoint = string.IsNullOrWhiteSpace(settings.Endpoint) ? DefaultEndpoint : settings.Endpoint.TrimEnd('/');
        return new Uri($"{endpoint}/accounts/{Uri.EscapeDataString(settings.AccountId!)}/{path}");
    }

    /// <summary>
    /// The header Cloudflare AI Gateway reads its own token from, when the gateway is authenticated.
    /// </summary>
    public const string GatewayAuthHeader = "cf-aig-authorization";

    /// <summary>
    /// True when a gateway ID is configured, so inference requests go through AI Gateway.
    /// </summary>
    public static bool UsesGateway(CloudflareProviderSettings settings)
        => !string.IsNullOrWhiteSpace(settings.GatewayId);

    /// <summary>
    /// Builds the URL for an inference call. <paramref name="workersAiPath"/> is relative to the Workers AI
    /// root: <c>v1</c> for the OpenAI-compatible route, or <c>@cf/vendor/model</c> for a model run. Without a
    /// gateway this is <c>{Endpoint}/accounts/{AccountId}/ai/{path}</c> (run calls under <c>ai/run/</c>); with
    /// one it is <c>{GatewayEndpoint}/{AccountId}/{GatewayId}/workers-ai/{path}</c>. Model listing and the
    /// connection check are not inference, and keep using <see cref="BuildAccountUri"/>.
    /// </summary>
    public static Uri BuildInferenceUri(CloudflareProviderSettings settings, string workersAiPath, bool isRun)
    {
        if (!UsesGateway(settings))
        {
            return BuildAccountUri(settings, isRun ? $"ai/run/{workersAiPath}" : $"ai/{workersAiPath}");
        }

        var endpoint = string.IsNullOrWhiteSpace(settings.GatewayEndpoint) ? DefaultGatewayEndpoint : settings.GatewayEndpoint.TrimEnd('/');
        return new Uri(
            $"{endpoint}/{Uri.EscapeDataString(settings.AccountId!)}/{Uri.EscapeDataString(settings.GatewayId!.Trim())}/workers-ai/{workersAiPath}");
    }

    /// <summary>
    /// Builds the base URL the OpenAI client uses for embeddings. Without a gateway this is the same OpenAI-compatible
    /// Workers AI route as chat. AI Gateway's <c>workers-ai/v1</c> route does not carry embeddings (it answers 401), so
    /// with a gateway embeddings use its unified <c>compat</c> route instead, which takes the model as
    /// <c>workers-ai/{modelId}</c> (see <see cref="GetEmbeddingModelName"/>).
    /// </summary>
    public static Uri BuildEmbeddingUri(CloudflareProviderSettings settings)
    {
        if (!UsesGateway(settings))
        {
            return BuildInferenceUri(settings, "v1", isRun: false);
        }

        var endpoint = string.IsNullOrWhiteSpace(settings.GatewayEndpoint) ? DefaultGatewayEndpoint : settings.GatewayEndpoint.TrimEnd('/');
        return new Uri(
            $"{endpoint}/{Uri.EscapeDataString(settings.AccountId!)}/{Uri.EscapeDataString(settings.GatewayId!.Trim())}/compat");
    }

    /// <summary>
    /// The model name to send for an embedding request: the plain model ID, or <c>workers-ai/{modelId}</c> on
    /// AI Gateway's unified route, which picks the provider from that prefix.
    /// </summary>
    public static string GetEmbeddingModelName(CloudflareProviderSettings settings, string modelId)
        => UsesGateway(settings) ? $"workers-ai/{modelId}" : modelId;

    /// <summary>
    /// Builds a request with the API token. <paramref name="isInference"/> also adds the gateway token, which
    /// must only go to the gateway, never to <c>Endpoint</c> (model search, connection check).
    /// </summary>
    public static HttpRequestMessage CreateRequest(HttpMethod method, Uri uri, CloudflareProviderSettings settings, string? json = null, bool isInference = false)
    {
        var request = new HttpRequestMessage(method, uri);
        if (json is not null)
        {
            request.Content = new StringContent(json, Encoding.UTF8, "application/json");
        }

        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", settings.ApiToken);
        if (isInference && UsesGateway(settings) && !string.IsNullOrWhiteSpace(settings.GatewayToken))
        {
            request.Headers.TryAddWithoutValidation(GatewayAuthHeader, $"Bearer {settings.GatewayToken}");
        }

        return request;
    }

    /// <summary>
    /// Builds the exception for a failed response (and disposes it): an <see cref="HttpRequestException"/>
    /// carrying the status code, with Cloudflare's <c>errors[].code</c> and message when the body has them.
    /// The API token is never part of the message.
    /// </summary>
    public static async Task<HttpRequestException> CreateExceptionAsync(
        HttpResponseMessage response,
        CloudflareProviderSettings settings,
        CancellationToken cancellationToken)
    {
        var statusCode = response.StatusCode;
        string body;
        try
        {
            body = await response.Content.ReadAsStringAsync(cancellationToken);
        }
        finally
        {
            response.Dispose();
        }

        var detail = Describe(TryFormatErrors(body) ?? body, settings.ApiToken, settings.GatewayToken);
        return new HttpRequestException(
            $"Cloudflare returned {(int)statusCode} ({statusCode}). {detail}".TrimEnd(),
            inner: null,
            statusCode: statusCode);
    }

    /// <summary>
    /// Formats an <c>errors</c> array (<c>[{ code, message }]</c>) as <c>[code] message</c> pairs, or returns
    /// <see langword="null"/> when <paramref name="body"/> isn't JSON or has no such array.
    /// </summary>
    public static string? TryFormatErrors(string body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            return TryFormatErrors(document.RootElement);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public static string? TryFormatErrors(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object
            || !root.TryGetProperty("errors", out var errors)
            || errors.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        var parts = new List<string>();
        foreach (var error in errors.EnumerateArray())
        {
            if (error.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            var code = error.TryGetProperty("code", out var c) ? c.ToString() : null;
            var message = error.TryGetProperty("message", out var m) && m.ValueKind == JsonValueKind.String ? m.GetString() : null;
            if (code is null && message is null)
            {
                continue;
            }

            parts.Add(code is null ? message! : $"[{code}] {message}".TrimEnd());
        }

        return parts.Count == 0 ? null : string.Join("; ", parts);
    }

    /// <summary>
    /// Makes Cloudflare-supplied text safe to put in a message: the token is masked first, then the length
    /// is capped, so a token straddling the cap can't leave a readable fragment behind.
    /// </summary>
    public static string Describe(string text, string? token, string? gatewayToken = null)
    {
        var redacted = string.IsNullOrEmpty(token) ? text : text.Replace(token, "***", StringComparison.Ordinal);
        if (!string.IsNullOrEmpty(gatewayToken))
        {
            redacted = redacted.Replace(gatewayToken, "***", StringComparison.Ordinal);
        }

        return redacted.Length <= MaxFallbackBodyLength ? redacted : redacted[..MaxFallbackBodyLength] + "...";
    }
}
