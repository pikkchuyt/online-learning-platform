using LearnHub.Domain.Entities;

namespace LearnHub.Domain.Interfaces;

public interface ILessonRepository
{
    Task<IReadOnlyList<Lesson>> GetByCourseAsync(Guid courseId, CancellationToken ct = default);
    Task<Lesson?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<int> CountByCourseAsync(Guid courseId, CancellationToken ct = default);
    Task<bool> OrderTakenAsync(Guid courseId, int order, Guid? exceptLessonId, CancellationToken ct = default);
    Task<int> GetMaxOrderAsync(Guid courseId, CancellationToken ct = default);
    Task AddAsync(Lesson lesson, CancellationToken ct = default);
    void Remove(Lesson lesson);
    Task SaveChangesAsync(CancellationToken ct = default);
}
