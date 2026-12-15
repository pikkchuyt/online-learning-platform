namespace LearnHub.Domain.Entities;

/// <summary>Файл-матеріал уроку (PDF, відео, зображення). Сам файл лежить у сховищі, у БД — метадані.</summary>
public class LessonMaterial
{
    public Guid Id { get; set; }
    public string OriginalFileName { get; set; } = string.Empty;
    public string StoredFileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public DateTime UploadedAt { get; set; }

    public Guid LessonId { get; set; }
    public Lesson? Lesson { get; set; }
}
