using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Serialization;

using LearnHub.Application.Videos;
using LearnHub.Domain.Exceptions;

using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace LearnHub.Infrastructure.External;

/// <summary>
/// Typed HttpClient до oEmbed API відео-хостингів. Тайм-аути й повтори — у resilience-pipeline
/// (див. DependencyInjection), тут — вибір провайдера, розбір відповіді, кешування і
/// перетворення мережевих збоїв на ExternalServiceException.
/// </summary>
public sealed class OEmbedVideoClient(HttpClient http, IMemoryCache cache, IOptions<VideoMetadataOptions> options)
    : IVideoMetadataClient
{
    private readonly VideoMetadataOptions _options = options.Value;

    public async Task<VideoInfo?> GetAsync(string videoUrl, CancellationToken ct = default)
    {
        var cacheKey = $"video:{videoUrl}";
        if (cache.TryGetValue(cacheKey, out VideoInfo? cached))
        {
            return cached is null ? null : cached with { FromCache = true };
        }

        var (provider, endpoint) = Resolve(videoUrl);
        if (endpoint is null)
        {
            return null;
        }

        var requestUri = $"{endpoint}?format=json&url={Uri.EscapeDataString(videoUrl)}";
        HttpResponseMessage response;
        try
        {
            response = await http.GetAsync(requestUri, ct);
        }
        catch (HttpRequestException ex)
        {
            throw new ExternalServiceException($"{provider} is unavailable: {ex.Message}", ex);
        }
        catch (TaskCanceledException ex) when (!ct.IsCancellationRequested)
        {
            throw new ExternalServiceException($"{provider} did not respond in time.", ex);
        }
        catch (Polly.Timeout.TimeoutRejectedException ex)
        {
            throw new ExternalServiceException($"{provider} did not respond in time.", ex);
        }

        using (response)
        {
            if (response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden or HttpStatusCode.BadRequest)
            {
                // Відео немає / приватне — кешуємо «порожній» результат ненадовго.
                cache.Set<VideoInfo?>(cacheKey, null, TimeSpan.FromMinutes(5));
                return null;
            }

            if (!response.IsSuccessStatusCode)
            {
                throw new ExternalServiceException($"{provider} returned {(int)response.StatusCode}.");
            }

            var body = await response.Content.ReadFromJsonAsync<OEmbedResponse>(ct)
                ?? throw new ExternalServiceException($"{provider} returned an empty body.");

            var info = new VideoInfo(provider, body.Title ?? "(без назви)", body.AuthorName, body.ThumbnailUrl, body.Duration, false);
            cache.Set<VideoInfo?>(cacheKey, info, TimeSpan.FromMinutes(_options.CacheMinutes));
            return info;
        }
    }

    private (string Provider, string? Endpoint) Resolve(string videoUrl)
    {
        if (!Uri.TryCreate(videoUrl, UriKind.Absolute, out var uri))
        {
            return ("unknown", null);
        }

        var host = uri.Host.ToUpperInvariant();
        if (host.EndsWith("YOUTUBE.COM", StringComparison.Ordinal) || host == "YOUTU.BE")
        {
            return ("YouTube", _options.YouTubeOEmbedUrl);
        }

        if (host.EndsWith("VIMEO.COM", StringComparison.Ordinal))
        {
            return ("Vimeo", _options.VimeoOEmbedUrl);
        }

        return (uri.Host, null);
    }

    private sealed record OEmbedResponse(
        [property: JsonPropertyName("title")] string? Title,
        [property: JsonPropertyName("author_name")] string? AuthorName,
        [property: JsonPropertyName("thumbnail_url")] string? ThumbnailUrl,
        [property: JsonPropertyName("duration")] int? Duration);
}
