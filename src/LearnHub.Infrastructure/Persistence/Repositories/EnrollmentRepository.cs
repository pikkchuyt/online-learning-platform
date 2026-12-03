using LearnHub.Domain.Entities;
using LearnHub.Domain.Interfaces;

using Microsoft.EntityFrameworkCore;

namespace LearnHub.Infrastructure.Persistence.Repositories;

public sealed class EnrollmentRepository(AppDbContext db) : IEnrollmentRepository
{
    public Task<Enrollment?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        db.Enrollments.FirstOrDefaultAsync(e => e.Id == id, ct);

    public Task<Enrollment?> GetWithProgressAsync(Guid id, CancellationToken ct = default) =>
        db.Enrollments
            .Include(e => e.Student)
            .Include(e => e.Course).ThenInclude(c => c!.Lessons)
            .Include(e => e.Progress).ThenInclude(p => p.Lesson)
            .AsSplitQuery()
            .FirstOrDefaultAsync(e => e.Id == id, ct);

    // Include(Student) — інакше ім'я студента тягнулося б окремим запитом на кожен запис.
    public async Task<IReadOnlyList<Enrollment>> GetForCourseAsync(Guid courseId, CancellationToken ct = default) =>
        await db.Enrollments.AsNoTracking()
            .Include(e => e.Student)
            .Where(e => e.CourseId == courseId)
            .OrderBy(e => e.EnrolledAt)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<Enrollment>> GetForStudentAsync(Guid studentId, CancellationToken ct = default) =>
        await db.Enrollments.AsNoTracking()
            .Include(e => e.Course).ThenInclude(c => c!.Lessons)
            .Include(e => e.Progress).ThenInclude(p => p.Lesson)
            .Where(e => e.StudentId == studentId)
            .OrderByDescending(e => e.EnrolledAt)
            .AsSplitQuery()
            .ToListAsync(ct);

    public Task<int> CountByCourseAsync(Guid courseId, CancellationToken ct = default) =>
        db.Enrollments.CountAsync(e => e.CourseId == courseId, ct);

    public Task<bool> ExistsAsync(Guid courseId, Guid studentId, CancellationToken ct = default) =>
        db.Enrollments.AnyAsync(e => e.CourseId == courseId && e.StudentId == studentId, ct);

    public async Task AddAsync(Enrollment enrollment, CancellationToken ct = default) =>
        await db.Enrollments.AddAsync(enrollment, ct);

    public void Remove(Enrollment enrollment) => db.Enrollments.Remove(enrollment);

    public Task SaveChangesAsync(CancellationToken ct = default) => db.SaveChangesAsync(ct);
}
