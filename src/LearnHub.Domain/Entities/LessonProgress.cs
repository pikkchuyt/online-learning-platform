namespace LearnHub.Domain.Entities;

/// <summary>Факт проходження уроку в межах запису на курс (Progress).</summary>
public class LessonProgress
{
    public Guid Id { get; set; }
    public DateTime CompletedAt { get; set; }
    public int? QuizScore { get; set; }

    public Guid EnrollmentId { get; set; }
    public Enrollment? Enrollment { get; set; }

    public Guid LessonId { get; set; }
    public Lesson? Lesson { get; set; }
}
