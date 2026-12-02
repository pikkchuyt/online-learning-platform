using LearnHub.Domain.Entities;
using LearnHub.Domain.Interfaces;

using Microsoft.EntityFrameworkCore;

namespace LearnHub.Infrastructure.Persistence.Repositories;

public sealed class CourseRepository(AppDbContext db) : ICourseRepository
{
    public async Task<IReadOnlyList<Course>> GetAllAsync(CancellationToken ct = default) =>
        await db.Courses.AsNoTracking().OrderBy(c => c.Title).ToListAsync(ct);

    public Task<Course?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        db.Courses.FirstOrDefaultAsync(c => c.Id == id, ct);

    public async Task AddAsync(Course course, CancellationToken ct = default) =>
        await db.Courses.AddAsync(course, ct);

    public void Remove(Course course) => db.Courses.Remove(course);

    public Task SaveChangesAsync(CancellationToken ct = default) => db.SaveChangesAsync(ct);
}