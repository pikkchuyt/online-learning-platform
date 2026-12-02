using LearnHub.Domain.Entities;
using LearnHub.Domain.Interfaces;

using Microsoft.EntityFrameworkCore;

namespace LearnHub.Infrastructure.Persistence.Repositories;

public sealed class MaterialRepository(AppDbContext db) : IMaterialRepository
{
    public async Task<IReadOnlyList<LessonMaterial>> GetByLessonAsync(Guid lessonId, CancellationToken ct = default) =>
        await db.LessonMaterials.AsNoTracking()
            .Where(m => m.LessonId == lessonId)
            .OrderBy(m => m.UploadedAt)
            .ToListAsync(ct);

    public Task<LessonMaterial?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        db.LessonMaterials.FirstOrDefaultAsync(m => m.Id == id, ct);

    public async Task AddAsync(LessonMaterial material, CancellationToken ct = default) =>
        await db.LessonMaterials.AddAsync(material, ct);

    public void Remove(LessonMaterial material) => db.LessonMaterials.Remove(material);

    public Task SaveChangesAsync(CancellationToken ct = default) => db.SaveChangesAsync(ct);
}
