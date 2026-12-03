using LearnHub.Domain.Entities;

namespace LearnHub.Domain.Interfaces;

public interface IJobRepository
{
    Task<BackgroundJob?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<BackgroundJob?> FindActiveAsync(string type, Guid targetId, CancellationToken ct = default);
    Task<IReadOnlyList<Guid>> GetUnfinishedIdsAsync(CancellationToken ct = default);
    Task AddAsync(BackgroundJob job, CancellationToken ct = default);
    Task SaveChangesAsync(CancellationToken ct = default);
}

public interface ICertificateRepository
{
    Task<Certificate?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<Certificate?> GetByEnrollmentAsync(Guid enrollmentId, CancellationToken ct = default);
    Task AddAsync(Certificate certificate, CancellationToken ct = default);
    Task SaveChangesAsync(CancellationToken ct = default);
}
