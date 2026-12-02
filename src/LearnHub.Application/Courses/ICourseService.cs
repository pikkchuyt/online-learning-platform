using LearnHub.Domain.Common;

namespace LearnHub.Application.Courses;

/// <summary>Бізнес-логіка роботи з курсами (шар між контролером і репозиторієм).</summary>
public interface ICourseService
{
    Task<PagedResult<CourseListItemDto>> SearchAsync(CourseQuery query, CancellationToken ct = default);
    Task<CourseDetailsDto> GetAsync(Guid id, CancellationToken ct = default);
    Task<CourseDetailsDto> CreateAsync(CreateCourseRequest request, CancellationToken ct = default);
    Task<CourseDetailsDto> UpdateAsync(Guid id, UpdateCourseRequest request, CancellationToken ct = default);
    Task DeleteAsync(Guid id, CancellationToken ct = default);
}
