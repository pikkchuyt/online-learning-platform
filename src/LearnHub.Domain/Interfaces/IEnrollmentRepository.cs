using LearnHub.Domain.Entities;

namespace LearnHub.Domain.Interfaces;

public interface IEnrollmentRepository
{
    Task<Enrollment?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<Enrollment?> GetWithProgressAsync(Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<Enrollment>> GetForCourseAsync(Guid courseId, CancellationToken ct = default);
    Task<IReadOnlyList<Enrollment>> GetForStudentAsync(Guid studentId, CancellationToken ct = default);
    Task<int> CountByCourseAsync(Guid courseId, CancellationToken ct = default);
    Task<bool> ExistsAsync(Guid courseId, Guid studentId, CancellationToken ct = default);
    Task AddAsync(Enrollment enrollment, CancellationToken ct = default);
    void Remove(Enrollment enrollment);
    Task SaveChangesAsync(CancellationToken ct = default);
}
