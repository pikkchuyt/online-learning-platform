namespace LearnHub.Domain.Queries;

public enum CourseSortField
{
    Title,
    CreatedAt,
    Students,
}

/// <summary>Параметри пошуку курсів (фільтр + сортування + сторінка).</summary>
public sealed record CourseFilter(
    string? Search,
    string? Category,
    Guid? TeacherId,
    bool? IsPublished,
    CourseSortField SortBy,
    bool Descending,
    int Page,
    int PageSize);
