using LearnHub.Application.Enrollments;

using Microsoft.AspNetCore.Mvc;

namespace LearnHub.Api.Controllers;

[ApiController]
[Produces("application/json")]
public sealed class EnrollmentsController(IEnrollmentService enrollments) : ControllerBase
{
    [HttpGet("api/courses/{courseId:guid}/enrollments")]
    public async Task<ActionResult<IReadOnlyList<EnrollmentDto>>> GetForCourse(Guid courseId, CancellationToken ct) =>
        Ok(await enrollments.GetForCourseAsync(courseId, ct));

    [HttpPost("api/courses/{courseId:guid}/enrollments")]
    public async Task<ActionResult<EnrollmentDto>> Enroll(Guid courseId, EnrollRequest request, CancellationToken ct)
    {
        var created = await enrollments.EnrollAsync(courseId, request, ct);
        return CreatedAtAction(nameof(GetProgress), new { id = created.Id }, created);
    }

    /// <summary>Прогрес студента за записом на курс.</summary>
    [HttpGet("api/enrollments/{id:guid}")]
    public async Task<ActionResult<EnrollmentProgressDto>> GetProgress(Guid id, CancellationToken ct) =>
        Ok(await enrollments.GetProgressAsync(id, ct));

    [HttpPost("api/enrollments/{id:guid}/progress")]
    public async Task<ActionResult<EnrollmentProgressDto>> CompleteLesson(Guid id, CompleteLessonRequest request, CancellationToken ct) =>
        Ok(await enrollments.CompleteLessonAsync(id, request, ct));

    [HttpDelete("api/enrollments/{id:guid}")]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken ct)
    {
        await enrollments.CancelAsync(id, ct);
        return NoContent();
    }
}
