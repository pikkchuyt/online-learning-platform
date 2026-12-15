using LearnHub.Application.Quizzes;
using LearnHub.Application.Security;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LearnHub.Api.Controllers;

/// <summary>Тести до уроків.</summary>
[ApiController]
[Tags("Quizzes")]
public sealed class QuizzesController(IQuizService quizzes) : ControllerBase
{
    /// <summary>Тест із питаннями (без правильних відповідей).</summary>
    [HttpGet("api/quizzes/{id:guid}")]
    [ProducesResponseType<QuizDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<QuizDto>> Get(Guid id, CancellationToken ct) =>
        Ok(await quizzes.GetAsync(id, ct));

    /// <summary>Створити тест до уроку.</summary>
    [HttpPost("api/lessons/{lessonId:guid}/quizzes")]
    [Authorize(Policy = Permissions.CoursesCreate)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<QuizDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    public async Task<ActionResult<QuizDto>> Create(Guid lessonId, CreateQuizRequest request, CancellationToken ct)
    {
        var created = await quizzes.CreateAsync(lessonId, request, ct);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    /// <summary>Видалити тест.</summary>
    [HttpDelete("api/quizzes/{id:guid}")]
    [Authorize(Policy = Permissions.CoursesCreate)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await quizzes.DeleteAsync(id, ct);
        return NoContent();
    }

    /// <summary>Надіслати відповіді. Якщо тест складено — урок зараховується в прогрес.</summary>
    /// <remarks>answers — індекси обраних варіантів у порядку питань з GET /api/quizzes/{id}.</remarks>
    [HttpPost("api/quizzes/{id:guid}/submit")]
    [Authorize(Policy = Permissions.Enroll)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<QuizResultDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    public async Task<ActionResult<QuizResultDto>> Submit(Guid id, SubmitQuizRequest request, CancellationToken ct) =>
        Ok(await quizzes.SubmitAsync(id, request, ct));
}
