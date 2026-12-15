using LearnHub.Domain.Entities;
using LearnHub.Domain.Interfaces;

using Microsoft.EntityFrameworkCore;

namespace LearnHub.Infrastructure.Persistence.Repositories;

public sealed class LessonRepository(AppDbContext db) : ILessonRepository
{
    public async Task<IReadOnlyList<Lesson>> GetByCourseAsync(Guid courseId, CancellationToken ct = default) =>
        await db.Lessons.AsNoTracking().Where(l => l.CourseId == courseId).OrderBy(l => l.Order).ToListAsync(ct);

    public Task<Lesson?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        db.Lessons.FirstOrDefaultAsync(l => l.Id == id, ct);

    public Task<int> CountByCourseAsync(Guid courseId, CancellationToken ct = default) =>
        db.Lessons.CountAsync(l => l.CourseId == courseId, ct);

    public Task<bool> OrderTakenAsync(Guid courseId, int order, Guid? exceptLessonId, CancellationToken ct = default) =>
        db.Lessons.AnyAsync(l => l.CourseId == courseId && l.Order == order && l.Id != exceptLessonId, ct);

    public async Task<int> GetMaxOrderAsync(Guid courseId, CancellationToken ct = default) =>
        await db.Lessons.Where(l => l.CourseId == courseId).MaxAsync(l => (int?)l.Order, ct) ?? 0;

    public async Task AddAsync(Lesson lesson, CancellationToken ct = default) => await db.Lessons.AddAsync(lesson, ct);

    public void Remove(Lesson lesson) => db.Lessons.Remove(lesson);

    public Task SaveChangesAsync(CancellationToken ct = default) => db.SaveChangesAsync(ct);
}
