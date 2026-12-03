using System.ComponentModel.DataAnnotations;

using LearnHub.Domain.Queries;

namespace LearnHub.Application.Courses;

/// <summary>Параметри рядка запиту для GET /api/courses.</summary>
public sealed class CourseQuery : IValidatableObject
{
    private static readonly string[] AllowedSort = ["title", "createdAt", "students"];

    /// <summary>Пошук за назвою (без урахування регістру).</summary>
    [StringLength(100)]
    public string? Search { get; init; }

    public string? Category { get; init; }

    public Guid? TeacherId { get; init; }

    public bool? IsPublished { get; init; }

    /// <summary>title | createdAt | students</summary>
    public string SortBy { get; init; } = "title";

    /// <summary>asc | desc</summary>
    public string Order { get; init; } = "asc";

    [Range(1, int.MaxValue)]
    public int Page { get; init; } = 1;

    [Range(1, 100)]
    public int PageSize { get; init; } = 20;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!AllowedSort.Contains(SortBy, StringComparer.OrdinalIgnoreCase))
        {
            yield return new ValidationResult(
                $"sortBy must be one of: {string.Join(", ", AllowedSort)}.", [nameof(SortBy)]);
        }

        if (!Order.Equals("asc", StringComparison.OrdinalIgnoreCase)
            && !Order.Equals("desc", StringComparison.OrdinalIgnoreCase))
        {
            yield return new ValidationResult("order must be 'asc' or 'desc'.", [nameof(Order)]);
        }
    }

    public CourseFilter ToFilter() => new(
        string.IsNullOrWhiteSpace(Search) ? null : Search.Trim(),
        string.IsNullOrWhiteSpace(Category) ? null : Category.Trim(),
        TeacherId,
        IsPublished,
        SortBy.ToUpperInvariant() switch
        {
            "CREATEDAT" => CourseSortField.CreatedAt,
            "STUDENTS" => CourseSortField.Students,
            _ => CourseSortField.Title,
        },
        Order.Equals("desc", StringComparison.OrdinalIgnoreCase),
        Page,
        PageSize);
}
