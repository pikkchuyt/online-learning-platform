using LearnHub.Application.Courses;
using LearnHub.Domain.Common;

using Microsoft.AspNetCore.Mvc;

namespace LearnHub.Api.Controllers;

[ApiController]
[Route("api/courses")]
[Produces("application/json")]
public sealed class CoursesController(ICourseService courses) : ControllerBase
{
    /// <summary>Список курсів із фільтрацією, сортуванням і пагінацією.</summary>
    [HttpGet]
    public async Task<ActionResult<PagedResult<CourseListItemDto>>> Search([FromQuery] CourseQuery query, CancellationToken ct) =>
        Ok(await courses.SearchAsync(query, ct));

    /// <summary>Курс разом із викладачем і переліком уроків.</summary>
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<CourseDetailsDto>> Get(Guid id, CancellationToken ct) =>
        Ok(await courses.GetAsync(id, ct));

    [HttpPost]
    public async Task<ActionResult<CourseDetailsDto>> Create(CreateCourseRequest request, CancellationToken ct)
    {
        var created = await courses.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<CourseDetailsDto>> Update(Guid id, UpdateCourseRequest request, CancellationToken ct) =>
        Ok(await courses.UpdateAsync(id, request, ct));

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await courses.DeleteAsync(id, ct);
        return NoContent();
    }
}
