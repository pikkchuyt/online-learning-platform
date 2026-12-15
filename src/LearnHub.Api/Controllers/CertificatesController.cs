using LearnHub.Application.Certificates;
using LearnHub.Application.Jobs;
using LearnHub.Application.Security;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LearnHub.Api.Controllers;

/// <summary>Сертифікати про завершення курсу (генеруються у фоні).</summary>
[ApiController]
[Tags("Certificates")]
public sealed class CertificatesController(ICertificateService certificates) : ControllerBase
{
    /// <summary>Замовити сертифікат. Відповідь повертається одразу, генерація йде у фоні.</summary>
    /// <response code="202">Задачу прийнято; стан — за посиланням у Location (GET /api/jobs/{id}).</response>
    /// <response code="409">Сертифікат уже видано.</response>
    /// <response code="422">Курс ще не завершено.</response>
    [HttpPost("api/enrollments/{enrollmentId:guid}/certificate")]
    [Authorize(Policy = Permissions.Enroll)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<JobDto>(StatusCodes.Status202Accepted)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    public async Task<ActionResult<JobDto>> RequestCertificate(Guid enrollmentId, CancellationToken ct)
    {
        var job = await certificates.RequestAsync(enrollmentId, ct);
        return AcceptedAtAction(nameof(GetJob), new { id = job.Id }, job);
    }

    /// <summary>Стан фонової задачі: Queued → Running → Succeeded / Failed.</summary>
    [HttpGet("api/jobs/{id:guid}")]
    [ProducesResponseType<JobDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<JobDto>> GetJob(Guid id, CancellationToken ct) =>
        Ok(await certificates.GetJobAsync(id, ct));

    /// <summary>Завантажити згенерований сертифікат (HTML).</summary>
    [HttpGet("api/certificates/{id:guid}/download")]
    [ProducesResponseType<FileStreamResult>(StatusCodes.Status200OK, "text/html")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<IActionResult> Download(Guid id, CancellationToken ct)
    {
        var file = await certificates.DownloadAsync(id, ct);
        return File(file.Content, "text/html; charset=utf-8", file.FileName);
    }
}
