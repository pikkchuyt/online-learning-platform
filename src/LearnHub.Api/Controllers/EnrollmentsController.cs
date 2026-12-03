using LearnHub.Application.Enrollments;
using LearnHub.Application.Security;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LearnHub.Api.Controllers;

/// <summary>Записи студентів на курси та прогрес.</summary>
[ApiController]
[Tags("Enrollments")]
public sealed class EnrollmentsController(IEnrollmentService enrollments) : ControllerBase
{
    /// <summary>Студенти, записані на курс (лише викладач курсу або адміністратор).</summary>
    /// <response code="403">Курс належить іншому викладачу / роль студента.</response>
    [HttpGet("api/courses/{courseId:guid}/enrollments")]
    [Authorize(Policy = Permissions.CoursesCreate)]
    [ProducesResponseType<IReadOnlyList<EnrollmentDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<IReadOnlyList<EnrollmentDto>>> GetForCourse(Guid courseId, CancellationToken ct) =>
        Ok(await enrollments.GetForCourseAsync(courseId, ct));

    /// <summary>Записатися на опублікований курс (студент записує себе; Id береться з токена).</summary>
    /// <response code="403">Записуватися можуть лише студенти.</response>
    /// <response code="409">Студент уже записаний.</response>
    /// <response code="422">Курс не опублікований.</response>
    [HttpPost("api/courses/{courseId:guid}/enrollments")]
    [Authorize(Policy = Permissions.Enroll)]
    [ProducesResponseType<EnrollmentDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    public async Task<ActionResult<EnrollmentDto>> Enroll(Guid courseId, CancellationToken ct)
    {
        var created = await enrollments.EnrollAsync(courseId, ct);
        return CreatedAtAction(nameof(GetProgress), new { id = created.Id }, created);
    }

    /// <summary>Мої записи на курси з прогресом.</summary>
    [HttpGet("api/me/enrollments")]
    [ProducesResponseType<IReadOnlyList<EnrollmentProgressDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<EnrollmentProgressDto>>> GetMine(CancellationToken ct) =>
        Ok(await enrollments.GetMineAsync(ct));

    /// <summary>Прогрес за записом (сам студент, викладач курсу або адміністратор).</summary>
    [HttpGet("api/enrollments/{id:guid}")]
    [ProducesResponseType<EnrollmentProgressDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<EnrollmentProgressDto>> GetProgress(Guid id, CancellationToken ct) =>
        Ok(await enrollments.GetProgressAsync(id, ct));

    /// <summary>Позначити урок пройденим (лише сам студент).</summary>
    /// <response code="403">Чужий запис.</response>
    /// <response code="409">Урок уже зараховано.</response>
    /// <response code="422">Урок не належить курсу запису.</response>
    [HttpPost("api/enrollments/{id:guid}/progress")]
    [Authorize(Policy = Permissions.Enroll)]
    [ProducesResponseType<EnrollmentProgressDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    public async Task<ActionResult<EnrollmentProgressDto>> CompleteLesson(Guid id, CompleteLessonRequest request, CancellationToken ct) =>
        Ok(await enrollments.CompleteLessonAsync(id, request, ct));

    /// <summary>Скасувати запис (сам студент, викладач курсу або адміністратор).</summary>
    [HttpDelete("api/enrollments/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken ct)
    {
        await enrollments.CancelAsync(id, ct);
        return NoContent();
    }
}
