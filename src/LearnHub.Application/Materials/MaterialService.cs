using LearnHub.Domain.Entities;
using LearnHub.Domain.Exceptions;
using LearnHub.Domain.Interfaces;

using Microsoft.Extensions.Options;

namespace LearnHub.Application.Materials;

public sealed record MaterialDto(
    Guid Id,
    Guid LessonId,
    string FileName,
    string ContentType,
    long SizeBytes,
    DateTime UploadedAt,
    string DownloadUrl);

public sealed record MaterialFile(Stream Content, string ContentType, string FileName);

public interface IMaterialService
{
    Task<IReadOnlyList<MaterialDto>> GetByLessonAsync(Guid lessonId, CancellationToken ct = default);
    Task<MaterialDto> UploadAsync(Guid lessonId, string fileName, long length, Stream content, CancellationToken ct = default);
    Task<MaterialFile> DownloadAsync(Guid id, CancellationToken ct = default);
    Task DeleteAsync(Guid id, CancellationToken ct = default);
}

public sealed class MaterialService(
    IMaterialRepository materials,
    ILessonRepository lessons,
    IFileStorage storage,
    IOptions<FileStorageOptions> options,
    TimeProvider clock) : IMaterialService
{
    public async Task<IReadOnlyList<MaterialDto>> GetByLessonAsync(Guid lessonId, CancellationToken ct = default)
    {
        _ = await lessons.GetByIdAsync(lessonId, ct) ?? throw NotFoundException.For("Lesson", lessonId);
        var list = await materials.GetByLessonAsync(lessonId, ct);
        return [.. list.Select(ToDto)];
    }

    public async Task<MaterialDto> UploadAsync(
        Guid lessonId, string fileName, long length, Stream content, CancellationToken ct = default)
    {
        _ = await lessons.GetByIdAsync(lessonId, ct) ?? throw NotFoundException.For("Lesson", lessonId);

        if (length == 0)
        {
            throw new BusinessRuleException("File is empty.");
        }

        if (length > options.Value.MaxFileSizeBytes)
        {
            throw new FileTooLargeException($"File exceeds the {options.Value.MaxFileSizeMb} MB limit.");
        }

        var extension = Path.GetExtension(fileName);
        if (!FileSignatures.IsAllowedExtension(extension))
        {
            throw new UnsupportedFileException(
                $"Allowed file types: {string.Join(", ", FileSignatures.AllowedExtensions)}.");
        }

        // Читаємо заголовок файла й звіряємо сигнатуру з розширенням.
        var buffered = new MemoryStream();
        await content.CopyToAsync(buffered, ct);
        buffered.Position = 0;
        var header = new byte[Math.Min(FileSignatures.HeaderLength, (int)buffered.Length)];
        _ = await buffered.ReadAsync(header, ct);
        buffered.Position = 0;

        var contentType = FileSignatures.Detect(extension, header)
            ?? throw new UnsupportedFileException("File content does not match its extension.");

        // Випадкове ім'я на диску: не довіряємо імені від клієнта (path traversal, колізії).
        var material = new LessonMaterial
        {
            Id = Guid.NewGuid(),
            LessonId = lessonId,
            OriginalFileName = Path.GetFileName(fileName),
            StoredFileName = $"{Guid.NewGuid():N}{extension.ToLowerInvariant()}",
            ContentType = contentType,
            SizeBytes = buffered.Length,
            UploadedAt = clock.GetUtcNow().UtcDateTime,
        };

        await storage.SaveAsync(material.StoredFileName, buffered, ct);
        try
        {
            await materials.AddAsync(material, ct);
            await materials.SaveChangesAsync(ct);
        }
        catch
        {
            // БД не прийняла запис — прибираємо файл, щоб не лишалось «сиріт».
            storage.Delete(material.StoredFileName);
            throw;
        }

        return ToDto(material);
    }

    public async Task<MaterialFile> DownloadAsync(Guid id, CancellationToken ct = default)
    {
        var material = await materials.GetByIdAsync(id, ct) ?? throw NotFoundException.For("Material", id);
        var stream = storage.OpenRead(material.StoredFileName)
            ?? throw new NotFoundException($"File for material '{id}' is missing in storage.");
        return new MaterialFile(stream, material.ContentType, material.OriginalFileName);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct = default)
    {
        var material = await materials.GetByIdAsync(id, ct) ?? throw NotFoundException.For("Material", id);
        materials.Remove(material);
        await materials.SaveChangesAsync(ct);
        storage.Delete(material.StoredFileName);
    }

    private static MaterialDto ToDto(LessonMaterial m) => new(
        m.Id, m.LessonId, m.OriginalFileName, m.ContentType, m.SizeBytes, m.UploadedAt,
        $"/api/materials/{m.Id}/download");
}
