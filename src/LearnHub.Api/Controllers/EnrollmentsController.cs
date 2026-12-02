using LearnHub.Application.Enrollments;

using Microsoft.AspNetCore.Mvc;

namespace LearnHub.Api.Controllers;

/// <summary>Записи студентів на курси та прогрес.</summary>
[ApiController]
[Tags("Enrollments")]
public sealed class EnrollmentsController(IEnrollmentService enrollments) : ControllerBase
{
    /// <summary>Студенти, записані на курс.</summary>
    [HttpGet("api/courses/{courseId:guid}/enrollments")]
    [ProducesResponseType<IReadOnlyList<EnrollmentDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<IReadOnlyList<EnrollmentDto>>> GetForCourse(Guid courseId, CancellationToken ct) =>
        Ok(await enrollments.GetForCourseAsync(courseId, ct));

    /// <summary>Записати студента на опублікований курс.</summary>
    /// <response code="409">Студент уже записаний.</response>
    /// <response code="422">Курс не опублікований або користувач не студент.</response>
    [HttpPost("api/courses/{courseId:guid}/enrollments")]
    [ProducesResponseType<EnrollmentDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    public async Task<ActionResult<EnrollmentDto>> Enroll(Guid courseId, EnrollRequest request, CancellationToken ct)
    {
        var created = await enrollments.EnrollAsync(courseId, request, ct);
        return CreatedAtAction(nameof(GetProgress), new { id = created.Id }, created);
    }

    /// <summary>Прогрес студента за записом на курс.</summary>
    [HttpGet("api/enrollments/{id:guid}")]
    [ProducesResponseType<EnrollmentProgressDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<EnrollmentProgressDto>> GetProgress(Guid id, CancellationToken ct) =>
        Ok(await enrollments.GetProgressAsync(id, ct));

    /// <summary>Позначити урок пройденим.</summary>
    /// <response code="409">Урок уже зараховано.</response>
    /// <response code="422">Урок не належить курсу запису.</response>
    [HttpPost("api/enrollments/{id:guid}/progress")]
    [ProducesResponseType<EnrollmentProgressDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    public async Task<ActionResult<EnrollmentProgressDto>> CompleteLesson(Guid id, CompleteLessonRequest request, CancellationToken ct) =>
        Ok(await enrollments.CompleteLessonAsync(id, request, ct));

    /// <summary>Скасувати запис на курс.</summary>
    [HttpDelete("api/enrollments/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken ct)
    {
        await enrollments.CancelAsync(id, ct);
        return NoContent();
    }
}
