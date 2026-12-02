using LearnHub.Application.Courses;
using LearnHub.Domain.Common;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LearnHub.Api.Controllers;

/// <summary>Курси платформи.</summary>
[ApiController]
[Route("api/courses")]
[Tags("Courses")]
public sealed class CoursesController(ICourseService courses) : ControllerBase
{
    /// <summary>Список курсів із фільтрацією, сортуванням і пагінацією.</summary>
    /// <remarks>Приклад: <c>GET /api/courses?category=programming&amp;sortBy=students&amp;order=desc&amp;page=1&amp;pageSize=10</c></remarks>
    /// <response code="200">Сторінка курсів з метаданими пагінації.</response>
    /// <response code="400">Некоректні параметри (наприклад, pageSize &gt; 100).</response>
    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType<PagedResult<CourseListItemDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<ActionResult<PagedResult<CourseListItemDto>>> Search([FromQuery] CourseQuery query, CancellationToken ct) =>
        Ok(await courses.SearchAsync(query, ct));

    /// <summary>Курс разом із викладачем і переліком уроків.</summary>
    /// <param name="id">Ідентифікатор курсу.</param>
    /// <param name="ct">Токен скасування.</param>
    /// <response code="200">Курс знайдено.</response>
    /// <response code="404">Курсу не існує.</response>
    [HttpGet("{id:guid}")]
    [AllowAnonymous]
    [ProducesResponseType<CourseDetailsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<CourseDetailsDto>> Get(Guid id, CancellationToken ct) =>
        Ok(await courses.GetAsync(id, ct));

    /// <summary>Створити курс (чернетку, неопублікований).</summary>
    /// <response code="201">Курс створено, адреса — у заголовку Location.</response>
    /// <response code="400">Помилки валідації полів.</response>
    /// <response code="404">Викладача не знайдено.</response>
    /// <response code="422">Власником може бути лише викладач або адміністратор.</response>
    [HttpPost]
    [ProducesResponseType<CourseDetailsDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    public async Task<ActionResult<CourseDetailsDto>> Create(CreateCourseRequest request, CancellationToken ct)
    {
        var created = await courses.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    /// <summary>Оновити курс (зокрема опублікувати).</summary>
    /// <response code="200">Курс оновлено.</response>
    /// <response code="404">Курсу не існує.</response>
    /// <response code="422">Не можна опублікувати курс без уроків.</response>
    [HttpPut("{id:guid}")]
    [ProducesResponseType<CourseDetailsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    public async Task<ActionResult<CourseDetailsDto>> Update(Guid id, UpdateCourseRequest request, CancellationToken ct) =>
        Ok(await courses.UpdateAsync(id, request, ct));

    /// <summary>Видалити курс.</summary>
    /// <response code="204">Видалено.</response>
    /// <response code="404">Курсу не існує.</response>
    /// <response code="409">На курс записані студенти.</response>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await courses.DeleteAsync(id, ct);
        return NoContent();
    }
}
