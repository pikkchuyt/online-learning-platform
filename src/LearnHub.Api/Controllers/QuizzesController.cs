using LearnHub.Application.Quizzes;

using Microsoft.AspNetCore.Mvc;

namespace LearnHub.Api.Controllers;

[ApiController]
[Produces("application/json")]
public sealed class QuizzesController(IQuizService quizzes) : ControllerBase
{
    [HttpGet("api/quizzes/{id:guid}")]
    public async Task<ActionResult<QuizDto>> Get(Guid id, CancellationToken ct) =>
        Ok(await quizzes.GetAsync(id, ct));

    [HttpPost("api/lessons/{lessonId:guid}/quizzes")]
    public async Task<ActionResult<QuizDto>> Create(Guid lessonId, CreateQuizRequest request, CancellationToken ct)
    {
        var created = await quizzes.CreateAsync(lessonId, request, ct);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpDelete("api/quizzes/{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await quizzes.DeleteAsync(id, ct);
        return NoContent();
    }

    /// <summary>Надіслати відповіді. Якщо тест складено — урок зараховується в прогрес.</summary>
    [HttpPost("api/quizzes/{id:guid}/submit")]
    public async Task<ActionResult<QuizResultDto>> Submit(Guid id, SubmitQuizRequest request, CancellationToken ct) =>
        Ok(await quizzes.SubmitAsync(id, request, ct));
}
