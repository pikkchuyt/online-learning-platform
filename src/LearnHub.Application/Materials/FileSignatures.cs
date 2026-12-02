namespace LearnHub.Application.Materials;

/// <summary>
/// Перевірка типу за «магічними» байтами, а не за розширенням чи Content-Type від клієнта,
/// які легко підробити.
/// </summary>
public static class FileSignatures
{
    private static readonly Dictionary<string, (string ContentType, Func<byte[], bool> Matches)> Known =
        new(StringComparer.OrdinalIgnoreCase)
        {
            [".pdf"] = ("application/pdf", h => StartsWith(h, "%PDF-"u8)),
            [".png"] = ("image/png", h => StartsWith(h, [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A])),
            [".jpg"] = ("image/jpeg", h => StartsWith(h, [0xFF, 0xD8, 0xFF])),
            [".jpeg"] = ("image/jpeg", h => StartsWith(h, [0xFF, 0xD8, 0xFF])),
            [".mp4"] = ("video/mp4", h => h.Length >= 8 && h.AsSpan(4, 4).SequenceEqual("ftyp"u8)),
        };

    public const int HeaderLength = 16;

    public static IEnumerable<string> AllowedExtensions => Known.Keys;

    /// <summary>Повертає Content-Type, якщо розширення дозволене і вміст йому відповідає.</summary>
    public static string? Detect(string extension, byte[] header) =>
        Known.TryGetValue(extension, out var entry) && entry.Matches(header) ? entry.ContentType : null;

    public static bool IsAllowedExtension(string extension) => Known.ContainsKey(extension);

    private static bool StartsWith(byte[] header, ReadOnlySpan<byte> signature) =>
        header.Length >= signature.Length && header.AsSpan(0, signature.Length).SequenceEqual(signature);
}
