namespace LearnHub.Domain.ReadModels;

/// <summary>Рядок списку курсів, сформований одним SQL-запитом (проєкція).</summary>
public sealed record CourseSummary(
    Guid Id,
    string Title,
    string Category,
    bool IsPublished,
    Guid TeacherId,
    string TeacherName,
    int LessonCount,
    int StudentCount,
    DateTime CreatedAt);
