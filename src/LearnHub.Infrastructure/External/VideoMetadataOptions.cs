namespace LearnHub.Infrastructure.External;

public sealed class VideoMetadataOptions
{
    public const string SectionName = "VideoMetadata";

    /// <summary>oEmbed-endpoint YouTube (ключ не потрібен).</summary>
    public string YouTubeOEmbedUrl { get; set; } = "https://www.youtube.com/oembed";

    /// <summary>oEmbed-endpoint Vimeo (повертає й тривалість).</summary>
    public string VimeoOEmbedUrl { get; set; } = "https://vimeo.com/api/oembed.json";

    /// <summary>Тайм-аут однієї спроби, с.</summary>
    public int AttemptTimeoutSeconds { get; set; } = 3;

    /// <summary>Загальний тайм-аут з урахуванням повторів, с.</summary>
    public int TotalTimeoutSeconds { get; set; } = 8;

    public int CacheMinutes { get; set; } = 60;
}
