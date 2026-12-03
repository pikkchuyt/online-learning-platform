using LearnHub.Application.Lessons;
using LearnHub.Application.Security;
using LearnHub.Application.Videos;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LearnHub.Api.Controllers;

/// <summary>Уроки курсу.</summary>
[ApiController]
[Tags("Lessons")]
public sealed class LessonsController(ILessonService lessons, IVideoInfoService videos) : ControllerBase
{
    /// <summary>Метадані відео уроку із зовнішнього відео-хостингу (YouTube / Vimeo oEmbed), з кешуванням.</summary>
    /// <response code="200">Метадані; fromCache=true — відповідь з кешу без запиту до хостингу.</response>
    /// <response code="404">Урок або відео не знайдено.</response>
    /// <response code="422">В уроці немає відео.</response>
    /// <response code="503">Відео-хостинг недоступний або не відповів вчасно.</response>
    [HttpGet("api/lessons/{id:guid}/video-info")]
    [ProducesResponseType<VideoInfo>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable, "application/problem+json")]
    public async Task<ActionResult<VideoInfo>> GetVideoInfo(Guid id, CancellationToken ct) =>
        Ok(await videos.GetForLessonAsync(id, ct));

    /// <summary>Уроки курсу в порядку проходження.</summary>
    /// <response code="404">Курсу не існує.</response>
    [HttpGet("api/courses/{courseId:guid}/lessons")]
    [AllowAnonymous]
    [ProducesResponseType<IReadOnlyList<LessonDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<IReadOnlyList<LessonDto>>> GetByCourse(Guid courseId, CancellationToken ct) =>
        Ok(await lessons.GetByCourseAsync(courseId, ct));

    /// <summary>Урок за ідентифікатором.</summary>
    [HttpGet("api/lessons/{id:guid}")]
    [ProducesResponseType<LessonDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<LessonDto>> Get(Guid id, CancellationToken ct) =>
        Ok(await lessons.GetAsync(id, ct));

    /// <summary>Додати урок. Якщо order не задано — урок стає останнім.</summary>
    /// <response code="409">Урок із таким порядковим номером уже є.</response>
    [HttpPost("api/courses/{courseId:guid}/lessons")]
    [Authorize(Policy = Permissions.CoursesCreate)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<LessonDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<LessonDto>> Create(Guid courseId, CreateLessonRequest request, CancellationToken ct)
    {
        var created = await lessons.CreateAsync(courseId, request, ct);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    /// <summary>Оновити урок.</summary>
    [HttpPut("api/lessons/{id:guid}")]
    [Authorize(Policy = Permissions.CoursesCreate)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<LessonDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<LessonDto>> Update(Guid id, UpdateLessonRequest request, CancellationToken ct) =>
        Ok(await lessons.UpdateAsync(id, request, ct));

    /// <summary>Видалити урок разом із тестами й матеріалами.</summary>
    [HttpDelete("api/lessons/{id:guid}")]
    [Authorize(Policy = Permissions.CoursesCreate)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await lessons.DeleteAsync(id, ct);
        return NoContent();
    }
}
