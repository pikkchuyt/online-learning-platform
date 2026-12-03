using System.ComponentModel.DataAnnotations;

namespace LearnHub.Application.Enrollments;

public sealed record EnrollRequest([Required] Guid StudentId);

public sealed record CompleteLessonRequest([Required] Guid LessonId);

public sealed record EnrollmentDto(
    Guid Id,
    Guid CourseId,
    Guid StudentId,
    string StudentName,
    string Status,
    DateTime EnrolledAt);

public sealed record CompletedLessonDto(Guid LessonId, string LessonTitle, DateTime CompletedAt, int? QuizScore);

public sealed record EnrollmentProgressDto(
    Guid Id,
    Guid CourseId,
    string CourseTitle,
    Guid StudentId,
    string Status,
    int TotalLessons,
    int CompletedLessons,
    double PercentComplete,
    IReadOnlyList<CompletedLessonDto> Completed);
