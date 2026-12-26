using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using MochiDesk.App.Models;

namespace MochiDesk.App.Services;

/// <summary>
/// Outcome of resolving an ambiguous window via cache or the Cloudflare AI proxy.
/// </summary>
public sealed record AiClassificationOutcome(
    ActivityCategory Category,
    string Reason,
    bool FromCache,
    bool UsedFallback);

public interface IAiContextResolver
{
    Task<AiClassificationOutcome> ResolveAmbiguousAsync(
        WindowContext context,
        string focusGoal,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Tier-2 AI classifier client: checks local TTL cache first, sanitizes titles locally,
/// calls the Cloudflare Workers proxy with a 5s timeout, logs sanitized payloads,
/// and silently falls back to Ambiguous on offline/429/timeout/unconfigured states.
/// </summary>
public sealed class AiProxyClient : IAiContextResolver, IDisposable
{
    private readonly AiClassificationCache _cache;
    private readonly TransparencyLogService _logService;
    private readonly HttpClient _httpClient;
    private readonly bool _ownsHttpClient;
    private readonly string _deviceId;
    private readonly Func<string?> _endpointProvider;

    public AiProxyClient(
        AiClassificationCache cache,
        TransparencyLogService logService,
        string deviceId,
        Func<string?> endpointProvider,
        HttpMessageHandler? httpMessageHandler = null,
        TimeSpan? timeout = null)
    {
        _cache = cache ?? throw new ArgumentNullException(nameof(cache));
        _logService = logService ?? throw new ArgumentNullException(nameof(logService));
        _deviceId = string.IsNullOrWhiteSpace(deviceId) ? Guid.NewGuid().ToString("N") : deviceId.Trim();
        _endpointProvider = endpointProvider ?? throw new ArgumentNullException(nameof(endpointProvider));

        TimeSpan effectiveTimeout = timeout ?? TimeSpan.FromSeconds(5);
        if (httpMessageHandler is not null)
        {
            _httpClient = new HttpClient(httpMessageHandler, disposeHandler: false)
            {
                Timeout = effectiveTimeout
            };
            _ownsHttpClient = true;
        }
        else
        {
            _httpClient = new HttpClient
            {
                Timeout = effectiveTimeout
            };
            _ownsHttpClient = true;
        }
    }

    public async Task<AiClassificationOutcome> ResolveAmbiguousAsync(
        WindowContext context,
        string focusGoal,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);

        string sanitizedTitle = TitleSanitizer.Sanitize(context.WindowTitle);
        string goal = (focusGoal ?? string.Empty).Trim();

        if (_cache.TryGet(context.ProcessName, sanitizedTitle, goal, out AiCacheEntry? cached) && cached is not null)
        {
            return new AiClassificationOutcome(cached.Category, cached.Reason, FromCache: true, UsedFallback: false);
        }

        string? endpoint = _endpointProvider()?.Trim();
        if (string.IsNullOrWhiteSpace(endpoint) || !Uri.TryCreate(endpoint, UriKind.Absolute, out Uri? endpointUri))
        {
            return new AiClassificationOutcome(ActivityCategory.Ambiguous, "AI proxy not configured", FromCache: false, UsedFallback: true);
        }

        if (string.IsNullOrWhiteSpace(sanitizedTitle))
        {
            sanitizedTitle = "(untitled)";
        }

        var requestBody = new ProxyClassifyRequest(
            _deviceId,
            goal,
            context.ProcessName,
            sanitizedTitle);

        try
        {
            using HttpResponseMessage response = await _httpClient.PostAsJsonAsync(endpointUri, requestBody, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return new AiClassificationOutcome(
                    ActivityCategory.Ambiguous,
                    $"Fallback HTTP {(int)response.StatusCode}",
                    FromCache: false,
                    UsedFallback: true);
            }

            ProxyClassifyResponse? parsed = await response.Content.ReadFromJsonAsync<ProxyClassifyResponse>(cancellationToken: cancellationToken);
            if (parsed is null || string.IsNullOrWhiteSpace(parsed.Category))
            {
                return new AiClassificationOutcome(ActivityCategory.Ambiguous, "Invalid AI response", FromCache: false, UsedFallback: true);
            }

            ActivityCategory category = string.Equals(parsed.Category, "Distraction", StringComparison.OrdinalIgnoreCase)
                ? ActivityCategory.Distraction
                : ActivityCategory.Work;

            string reason = string.IsNullOrWhiteSpace(parsed.Reason) ? "AI classification" : parsed.Reason.Trim();

            _cache.Set(context.ProcessName, sanitizedTitle, goal, category, reason);
            _logService.RecordAiSent(DateTimeOffset.UtcNow, context.ProcessName, sanitizedTitle, goal, category.ToString());

            return new AiClassificationOutcome(category, reason, FromCache: false, UsedFallback: false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return new AiClassificationOutcome(ActivityCategory.Ambiguous, "Cancelled", FromCache: false, UsedFallback: true);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            return new AiClassificationOutcome(ActivityCategory.Ambiguous, "Network/timeout fallback", FromCache: false, UsedFallback: true);
        }
    }

    public void Dispose()
    {
        if (_ownsHttpClient)
        {
            _httpClient.Dispose();
        }
    }

    private sealed record ProxyClassifyRequest(
        string DeviceId,
        string FocusGoal,
        string ProcessName,
        string SanitizedTitle);

    private sealed record ProxyClassifyResponse(
        string? Category,
        string? Reason,
        int? RemainingQuota);
}
