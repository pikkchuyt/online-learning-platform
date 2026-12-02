using LearnHub.Domain.Enums;

namespace LearnHub.Domain.Entities;

/// <summary>Запис студента на курс.</summary>
public class Enrollment
{
    public Guid Id { get; set; }
    public DateTime EnrolledAt { get; set; }
    public EnrollmentStatus Status { get; set; } = EnrollmentStatus.Active;

    public Guid CourseId { get; set; }
    public Course? Course { get; set; }

    public Guid StudentId { get; set; }
    public User? Student { get; set; }

    public ICollection<LessonProgress> Progress { get; set; } = [];
}
