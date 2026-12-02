namespace LearnHub.Application.Materials;

/// <summary>Абстракція сховища файлів (локальний диск зараз, S3-сумісне — у семестрі 8).</summary>
public interface IFileStorage
{
    Task SaveAsync(string storedFileName, Stream content, CancellationToken ct = default);
    Stream? OpenRead(string storedFileName);
    void Delete(string storedFileName);
}

public sealed class FileStorageOptions
{
    public const string SectionName = "FileStorage";

    /// <summary>Каталог для файлів (поза wwwroot — файли віддаються лише через API).</summary>
    public string RootPath { get; set; } = "storage/materials";

    public int MaxFileSizeMb { get; set; } = 50;

    public long MaxFileSizeBytes => MaxFileSizeMb * 1024L * 1024L;
}
