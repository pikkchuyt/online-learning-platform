using LearnHub.Domain.Enums;

namespace LearnHub.Domain.Entities;

/// <summary>Обліковий запис: адміністратор, викладач або студент.</summary>
public class User
{
    public Guid Id { get; set; }
    public string Email { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public UserRole Role { get; set; } = UserRole.Student;

    /// <summary>
    /// bcrypt-хеш пароля. Пароль у відкритому вигляді ніде не зберігається.
    /// null — обліковий запис створено через зовнішнього провайдера, вхід за паролем неможливий.
    /// </summary>
    public string? PasswordHash { get; set; }

    public DateTime CreatedAt { get; set; }

    public ICollection<Course> TaughtCourses { get; set; } = [];
    public ICollection<Enrollment> Enrollments { get; set; } = [];
    public ICollection<ExternalLogin> ExternalLogins { get; set; } = [];
}
