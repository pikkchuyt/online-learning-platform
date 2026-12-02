using LearnHub.Domain.Exceptions;
using LearnHub.Domain.Interfaces;

namespace LearnHub.Application.Videos;

/// <summary>Метадані відео з відео-хостингу (oEmbed).</summary>
public sealed record VideoInfo(
    string Provider,
    string Title,
    string? AuthorName,
    string? ThumbnailUrl,
    int? DurationSeconds,
    bool FromCache);

/// <summary>Клієнт зовнішнього REST API відео-хостингу.</summary>
public interface IVideoMetadataClient
{
    /// <returns>null — відео не знайдено або хостинг не підтримується.</returns>
    /// <exception cref="ExternalServiceException">Сервіс недоступний / тайм-аут.</exception>
    Task<VideoInfo?> GetAsync(string videoUrl, CancellationToken ct = default);
}

public interface IVideoInfoService
{
    Task<VideoInfo> GetForLessonAsync(Guid lessonId, CancellationToken ct = default);
}

public sealed class VideoInfoService(ILessonRepository lessons, IVideoMetadataClient client) : IVideoInfoService
{
    public async Task<VideoInfo> GetForLessonAsync(Guid lessonId, CancellationToken ct = default)
    {
        var lesson = await lessons.GetByIdAsync(lessonId, ct) ?? throw NotFoundException.For("Lesson", lessonId);
        if (string.IsNullOrWhiteSpace(lesson.VideoUrl))
        {
            throw new BusinessRuleException("Lesson has no video.");
        }

        return await client.GetAsync(lesson.VideoUrl, ct)
            ?? throw new NotFoundException("Video was not found on the hosting or the hosting is not supported.");
    }
}
