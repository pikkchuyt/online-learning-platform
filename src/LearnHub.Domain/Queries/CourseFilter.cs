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
    int PageSize)
{
    /// <summary>
    /// Видимість чернеток: null — лише опубліковані; Guid — опубліковані + чернетки цього викладача;
    /// <see cref="AllDrafts"/> — усі (адміністратор).
    /// </summary>
    public Guid? DraftsOf { get; init; }

    public static readonly Guid AllDrafts = Guid.Parse("ffffffff-ffff-ffff-ffff-ffffffffffff");
}
