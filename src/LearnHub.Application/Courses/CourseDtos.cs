using System.ComponentModel.DataAnnotations;

namespace LearnHub.Application.Courses;

public sealed record CourseListItemDto(
    Guid Id,
    string Title,
    string Category,
    bool IsPublished,
    Guid TeacherId,
    string TeacherName,
    int LessonCount,
    int StudentCount,
    DateTime CreatedAt);

public sealed record TeacherDto(Guid Id, string FullName, string Email);

public sealed record LessonSummaryDto(Guid Id, string Title, int Order);

public sealed record CourseDetailsDto(
    Guid Id,
    string Title,
    string Description,
    string Category,
    bool IsPublished,
    DateTime CreatedAt,
    TeacherDto Teacher,
    IReadOnlyList<LessonSummaryDto> Lessons);

public sealed record CreateCourseRequest(
    [Required, StringLength(200, MinimumLength = 3)] string Title,
    [StringLength(4000)] string? Description,
    [Required, StringLength(100, MinimumLength = 2)] string Category,
    [Required] Guid TeacherId);

public sealed record UpdateCourseRequest(
    [Required, StringLength(200, MinimumLength = 3)] string Title,
    [StringLength(4000)] string? Description,
    [Required, StringLength(100, MinimumLength = 2)] string Category,
    bool IsPublished);
