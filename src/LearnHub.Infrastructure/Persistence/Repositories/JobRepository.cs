using LearnHub.Domain.Entities;
using LearnHub.Domain.Enums;
using LearnHub.Domain.Interfaces;

using Microsoft.EntityFrameworkCore;

namespace LearnHub.Infrastructure.Persistence.Repositories;

public sealed class JobRepository(AppDbContext db) : IJobRepository
{
    public Task<BackgroundJob?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        db.BackgroundJobs.FirstOrDefaultAsync(j => j.Id == id, ct);

    public Task<BackgroundJob?> FindActiveAsync(string type, Guid targetId, CancellationToken ct = default) =>
        db.BackgroundJobs.FirstOrDefaultAsync(
            j => j.Type == type && j.TargetId == targetId && (j.Status == JobStatus.Queued || j.Status == JobStatus.Running), ct);

    public async Task<IReadOnlyList<Guid>> GetUnfinishedIdsAsync(CancellationToken ct = default) =>
        await db.BackgroundJobs
            .Where(j => j.Status == JobStatus.Queued || j.Status == JobStatus.Running)
            .OrderBy(j => j.CreatedAt)
            .Select(j => j.Id)
            .ToListAsync(ct);

    public async Task AddAsync(BackgroundJob job, CancellationToken ct = default) => await db.BackgroundJobs.AddAsync(job, ct);

    public Task SaveChangesAsync(CancellationToken ct = default) => db.SaveChangesAsync(ct);
}

public sealed class CertificateRepository(AppDbContext db) : ICertificateRepository
{
    public Task<Certificate?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        db.Certificates.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id, ct);

    public Task<Certificate?> GetByEnrollmentAsync(Guid enrollmentId, CancellationToken ct = default) =>
        db.Certificates.AsNoTracking().FirstOrDefaultAsync(c => c.EnrollmentId == enrollmentId, ct);

    public async Task AddAsync(Certificate certificate, CancellationToken ct = default) => await db.Certificates.AddAsync(certificate, ct);

    public Task SaveChangesAsync(CancellationToken ct = default) => db.SaveChangesAsync(ct);
}
