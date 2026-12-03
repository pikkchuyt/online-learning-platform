namespace LearnHub.Application.Courses;

public sealed record CourseDto(
    Guid Id,
    string Title,
    string Description,
    string Category,
    bool IsPublished,
    Guid TeacherId,
    DateTime CreatedAt);

public sealed record CreateCourseRequest(
    string Title,
    string Description,
    string Category,
    Guid TeacherId);