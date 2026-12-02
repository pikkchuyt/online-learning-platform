namespace LearnHub.Domain.Entities;

/// <summary>Простий тест до уроку.</summary>
public class Quiz
{
    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public int PassingScore { get; set; } = 60;

    public Guid LessonId { get; set; }
    public Lesson? Lesson { get; set; }

    public ICollection<QuizQuestion> Questions { get; set; } = [];
}
