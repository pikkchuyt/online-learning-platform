using LearnHub.Domain.Entities;

namespace LearnHub.Domain.Interfaces;

public interface IMaterialRepository
{
    Task<IReadOnlyList<LessonMaterial>> GetByLessonAsync(Guid lessonId, CancellationToken ct = default);
    Task<LessonMaterial?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task AddAsync(LessonMaterial material, CancellationToken ct = default);
    void Remove(LessonMaterial material);
    Task SaveChangesAsync(CancellationToken ct = default);
}
