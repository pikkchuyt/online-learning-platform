using LearnHub.Application.Lessons;

using Microsoft.AspNetCore.Mvc;

namespace LearnHub.Api.Controllers;

[ApiController]
[Produces("application/json")]
public sealed class LessonsController(ILessonService lessons) : ControllerBase
{
    [HttpGet("api/courses/{courseId:guid}/lessons")]
    public async Task<ActionResult<IReadOnlyList<LessonDto>>> GetByCourse(Guid courseId, CancellationToken ct) =>
        Ok(await lessons.GetByCourseAsync(courseId, ct));

    [HttpGet("api/lessons/{id:guid}")]
    public async Task<ActionResult<LessonDto>> Get(Guid id, CancellationToken ct) =>
        Ok(await lessons.GetAsync(id, ct));

    [HttpPost("api/courses/{courseId:guid}/lessons")]
    public async Task<ActionResult<LessonDto>> Create(Guid courseId, CreateLessonRequest request, CancellationToken ct)
    {
        var created = await lessons.CreateAsync(courseId, request, ct);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpPut("api/lessons/{id:guid}")]
    public async Task<ActionResult<LessonDto>> Update(Guid id, UpdateLessonRequest request, CancellationToken ct) =>
        Ok(await lessons.UpdateAsync(id, request, ct));

    [HttpDelete("api/lessons/{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await lessons.DeleteAsync(id, ct);
        return NoContent();
    }
}
