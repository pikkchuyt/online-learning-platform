using System.Globalization;
using System.Net;
using System.Text;

using LearnHub.Application.Jobs;
using LearnHub.Application.Materials;
using LearnHub.Application.Security;
using LearnHub.Domain.Entities;
using LearnHub.Domain.Enums;
using LearnHub.Domain.Exceptions;
using LearnHub.Domain.Interfaces;

using Microsoft.Extensions.Options;

namespace LearnHub.Application.Certificates;

public sealed class CertificateOptions
{
    public const string SectionName = "Certificates";

    /// <summary>Штучна затримка «рендерингу», щоб показати, що HTTP не чекає на тривалу операцію.</summary>
    public int RenderDelaySeconds { get; set; } = 3;
}

public sealed record CertificateFile(Stream Content, string FileName);

public interface ICertificateService
{
    /// <summary>Ставить генерацію сертифіката в чергу й одразу повертає задачу.</summary>
    Task<JobDto> RequestAsync(Guid enrollmentId, CancellationToken ct = default);
    Task<JobDto> GetJobAsync(Guid jobId, CancellationToken ct = default);
    Task<CertificateFile> DownloadAsync(Guid certificateId, CancellationToken ct = default);

    /// <summary>Виконується фоновим обробником, не в HTTP-запиті.</summary>
    Task ProcessAsync(Guid jobId, CancellationToken ct = default);
}

public sealed class CertificateService(
    IJobRepository jobs,
    IJobQueue queue,
    IEnrollmentRepository enrollments,
    ICertificateRepository certificates,
    IFileStorage storage,
    ICurrentUser currentUser,
    IOptions<CertificateOptions> options,
    TimeProvider clock) : ICertificateService
{
    public async Task<JobDto> RequestAsync(Guid enrollmentId, CancellationToken ct = default)
    {
        var enrollment = await enrollments.GetByIdAsync(enrollmentId, ct)
            ?? throw NotFoundException.For("Enrollment", enrollmentId);
        currentUser.EnsureOwner(enrollment);
        if (enrollment.Status != EnrollmentStatus.Completed)
        {
            throw new BusinessRuleException("Certificate is available only for completed courses.");
        }

        if (await certificates.GetByEnrollmentAsync(enrollmentId, ct) is not null)
        {
            throw new ConflictException("Certificate for this enrollment has already been issued.");
        }

        // Ідемпотентність: повторний запит повертає ту саму незавершену задачу.
        var active = await jobs.FindActiveAsync(JobTypes.Certificate, enrollmentId, ct);
        if (active is not null)
        {
            return ToDto(active);
        }

        var job = new BackgroundJob
        {
            Id = Guid.NewGuid(),
            Type = JobTypes.Certificate,
            TargetId = enrollmentId,
            CreatedAt = clock.GetUtcNow().UtcDateTime,
        };
        await jobs.AddAsync(job, ct);
        await jobs.SaveChangesAsync(ct);
        await queue.EnqueueAsync(job.Id, ct);
        return ToDto(job);
    }

    public async Task<JobDto> GetJobAsync(Guid jobId, CancellationToken ct = default)
    {
        var job = await jobs.GetByIdAsync(jobId, ct) ?? throw NotFoundException.For("Job", jobId);
        await EnsureCanReadAsync(job.TargetId, ct);
        return ToDto(job);
    }

    public async Task<CertificateFile> DownloadAsync(Guid certificateId, CancellationToken ct = default)
    {
        var cert = await certificates.GetByIdAsync(certificateId, ct)
            ?? throw NotFoundException.For("Certificate", certificateId);
        await EnsureCanReadAsync(cert.EnrollmentId, ct);
        var stream = storage.OpenRead(cert.StoredFileName)
            ?? throw new NotFoundException("Certificate file is missing.");
        return new CertificateFile(stream, $"certificate-{cert.Number}.html");
    }

    public async Task ProcessAsync(Guid jobId, CancellationToken ct = default)
    {
        var job = await jobs.GetByIdAsync(jobId, ct);
        if (job is null || job.Status is JobStatus.Succeeded or JobStatus.Failed)
        {
            return;
        }

        job.Status = JobStatus.Running;
        job.StartedAt = clock.GetUtcNow().UtcDateTime;
        job.Attempts++;
        await jobs.SaveChangesAsync(ct);

        try
        {
            var enrollment = await enrollments.GetWithProgressAsync(job.TargetId, ct)
                ?? throw NotFoundException.For("Enrollment", job.TargetId);

            // Імітація тривалого рендерингу (PDF-движок, підпис тощо).
            await Task.Delay(TimeSpan.FromSeconds(options.Value.RenderDelaySeconds), ct);

            var issuedAt = clock.GetUtcNow().UtcDateTime;
            var cert = new Certificate
            {
                Id = Guid.NewGuid(),
                EnrollmentId = enrollment.Id,
                Number = $"LH-{issuedAt:yyyyMMdd}-{enrollment.Id.ToString("N")[..8].ToUpperInvariant()}",
                StoredFileName = $"cert-{Guid.NewGuid():N}.html",
                IssuedAt = issuedAt,
            };

            using var html = new MemoryStream(Encoding.UTF8.GetBytes(RenderHtml(enrollment, cert)));
            await storage.SaveAsync(cert.StoredFileName, html, ct);
            await certificates.AddAsync(cert, ct);

            job.Status = JobStatus.Succeeded;
            job.ResultId = cert.Id;
            job.CompletedAt = clock.GetUtcNow().UtcDateTime;
            await certificates.SaveChangesAsync(ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            job.Status = JobStatus.Failed;
            job.Error = ex.Message;
            job.CompletedAt = clock.GetUtcNow().UtcDateTime;
            await jobs.SaveChangesAsync(CancellationToken.None);
        }
    }

    private async Task EnsureCanReadAsync(Guid enrollmentId, CancellationToken ct)
    {
        var enrollment = await enrollments.GetWithProgressAsync(enrollmentId, ct)
            ?? throw NotFoundException.For("Enrollment", enrollmentId);
        currentUser.EnsureCanRead(enrollment, enrollment.Course!);
    }

    private static string RenderHtml(Enrollment e, Certificate c)
    {
        // Дані користувача потрапляють у HTML — кодуємо їх (захист від XSS).
        static string H(string? s) => WebUtility.HtmlEncode(s ?? string.Empty);
        var date = c.IssuedAt.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);
        return $"""
            <!doctype html>
            <html lang="uk"><head><meta charset="utf-8"><title>Сертифікат {H(c.Number)}</title></head>
            <body style="font-family:sans-serif;text-align:center;padding:48px;border:8px double #345">
              <h1>Сертифікат</h1>
              <p>Засвідчує, що</p>
              <h2>{H(e.Student?.FullName)}</h2>
              <p>успішно завершив(-ла) курс</p>
              <h2>«{H(e.Course?.Title)}»</h2>
              <p>Уроків пройдено: {e.Progress.Count}</p>
              <p>№ {H(c.Number)} від {date}</p>
              <p>LearnHub</p>
            </body></html>
            """;
    }

    private static JobDto ToDto(BackgroundJob j) => new(
        j.Id,
        j.Type,
        j.Status.ToString(),
        j.TargetId,
        j.ResultId,
        j.ResultId is null ? null : $"/api/certificates/{j.ResultId}/download",
        j.Error,
        j.CreatedAt,
        j.StartedAt,
        j.CompletedAt);
}
