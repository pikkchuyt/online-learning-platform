namespace LearnHub.Domain.Entities;

/// <summary>Урок курсу з текстовими/відео-матеріалами.</summary>
public class Lesson
{
    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public string? VideoUrl { get; set; }
    public int Order { get; set; }
    public DateTime CreatedAt { get; set; }

    public Guid CourseId { get; set; }
    public Course? Course { get; set; }

    public ICollection<Quiz> Quizzes { get; set; } = [];
    public ICollection<LessonMaterial> Materials { get; set; } = [];
}
