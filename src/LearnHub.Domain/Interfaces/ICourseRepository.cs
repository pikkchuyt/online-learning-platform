using LearnHub.Domain.Entities;

namespace LearnHub.Domain.Interfaces;

/// <summary>Доступ до курсів. Реалізація — в Infrastructure (EF Core).</summary>
public interface ICourseRepository
{
    Task<IReadOnlyList<Course>> GetAllAsync(CancellationToken ct = default);
    Task<Course?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task AddAsync(Course course, CancellationToken ct = default);
    void Remove(Course course);
    Task SaveChangesAsync(CancellationToken ct = default);
}