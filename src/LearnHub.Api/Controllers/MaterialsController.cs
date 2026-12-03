using LearnHub.Application.Materials;
using LearnHub.Application.Security;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LearnHub.Api.Controllers;

/// <summary>Файли-матеріали уроків (PDF, MP4, PNG, JPEG).</summary>
[ApiController]
[Tags("Materials")]
public sealed class MaterialsController(IMaterialService materials) : ControllerBase
{
    /// <summary>Максимальний розмір тіла запиту для завантаження (трохи більший за ліміт файла).</summary>
    private const long UploadRequestLimit = 60L * 1024 * 1024;

    /// <summary>Матеріали уроку.</summary>
    [HttpGet("api/lessons/{lessonId:guid}/materials")]
    [ProducesResponseType<IReadOnlyList<MaterialDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<IReadOnlyList<MaterialDto>>> GetByLesson(Guid lessonId, CancellationToken ct) =>
        Ok(await materials.GetByLessonAsync(lessonId, ct));

    /// <summary>Завантажити файл до уроку (multipart/form-data, поле <c>file</c>).</summary>
    /// <remarks>Тип перевіряється за вмістом (сигнатурою), а не лише за розширенням. Ліміт розміру — FileStorage:MaxFileSizeMb.</remarks>
    /// <response code="201">Файл збережено.</response>
    /// <response code="400">Файл не передано.</response>
    /// <response code="413">Файл завеликий.</response>
    /// <response code="415">Непідтримуваний тип або вміст не відповідає розширенню.</response>
    [HttpPost("api/lessons/{lessonId:guid}/materials")]
    [Authorize(Policy = Permissions.CoursesCreate)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(UploadRequestLimit)]
    [RequestFormLimits(MultipartBodyLengthLimit = UploadRequestLimit)]
    [ProducesResponseType<MaterialDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status415UnsupportedMediaType, "application/problem+json")]
    public async Task<ActionResult<MaterialDto>> Upload(Guid lessonId, IFormFile file, CancellationToken ct)
    {
        await using var stream = file.OpenReadStream();
        var created = await materials.UploadAsync(lessonId, file.FileName, file.Length, stream, ct);
        return CreatedAtAction(nameof(Download), new { id = created.Id }, created);
    }

    /// <summary>Отримати файл матеріалу.</summary>
    [HttpGet("api/materials/{id:guid}/download")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<FileStreamResult>(StatusCodes.Status200OK, "application/octet-stream")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<IActionResult> Download(Guid id, CancellationToken ct)
    {
        var file = await materials.DownloadAsync(id, ct);
        return File(file.Content, file.ContentType, file.FileName, enableRangeProcessing: true);
    }

    /// <summary>Видалити матеріал (запис і файл).</summary>
    [HttpDelete("api/materials/{id:guid}")]
    [Authorize(Policy = Permissions.CoursesCreate)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await materials.DeleteAsync(id, ct);
        return NoContent();
    }
}
