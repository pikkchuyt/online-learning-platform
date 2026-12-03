using LearnHub.Domain.Common;
using LearnHub.Domain.Entities;
using LearnHub.Domain.Queries;
using LearnHub.Domain.ReadModels;

namespace LearnHub.Domain.Interfaces;

/// <summary>Доступ до курсів. Реалізація — в Infrastructure (EF Core).</summary>
public interface ICourseRepository
{
    Task<PagedResult<CourseSummary>> SearchAsync(CourseFilter filter, CancellationToken ct = default);
    Task<Course?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<Course?> GetWithLessonsAsync(Guid id, CancellationToken ct = default);
    Task<bool> ExistsAsync(Guid id, CancellationToken ct = default);
    Task AddAsync(Course course, CancellationToken ct = default);
    void Remove(Course course);
    Task SaveChangesAsync(CancellationToken ct = default);
}
