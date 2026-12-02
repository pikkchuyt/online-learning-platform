using System.ComponentModel.DataAnnotations;

namespace LearnHub.Application.Lessons;

public sealed record LessonDto(
    Guid Id,
    Guid CourseId,
    string Title,
    string Content,
    string? VideoUrl,
    int Order,
    DateTime CreatedAt);

public sealed record CreateLessonRequest(
    [Required, StringLength(200, MinimumLength = 3)] string Title,
    [Required, StringLength(20000)] string Content,
    [Url, StringLength(500)] string? VideoUrl,
    [Range(1, 1000)] int? Order);

public sealed record UpdateLessonRequest(
    [Required, StringLength(200, MinimumLength = 3)] string Title,
    [Required, StringLength(20000)] string Content,
    [Url, StringLength(500)] string? VideoUrl,
    [Range(1, 1000)] int Order);
