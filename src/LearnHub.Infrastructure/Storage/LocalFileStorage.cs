using LearnHub.Application.Materials;

using Microsoft.Extensions.Options;

namespace LearnHub.Infrastructure.Storage;

/// <summary>Зберігає файли в каталозі на диску (FileStorage:RootPath).</summary>
public sealed class LocalFileStorage(IOptions<FileStorageOptions> options) : IFileStorage
{
    private readonly string _root = Path.GetFullPath(options.Value.RootPath);

    public async Task SaveAsync(string storedFileName, Stream content, CancellationToken ct = default)
    {
        Directory.CreateDirectory(_root);
        await using var file = new FileStream(PathFor(storedFileName), FileMode.CreateNew, FileAccess.Write);
        await content.CopyToAsync(file, ct);
    }

    public Stream? OpenRead(string storedFileName)
    {
        var path = PathFor(storedFileName);
        return File.Exists(path) ? new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read) : null;
    }

    public void Delete(string storedFileName)
    {
        var path = PathFor(storedFileName);
        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }

    private string PathFor(string storedFileName)
    {
        // Захист від виходу за межі каталогу навіть якщо ім'я колись прийде ззовні.
        var full = Path.GetFullPath(Path.Combine(_root, Path.GetFileName(storedFileName)));
        return full.StartsWith(_root, StringComparison.Ordinal)
            ? full
            : throw new InvalidOperationException("Invalid storage path.");
    }
}
