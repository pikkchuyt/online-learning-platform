using LearnHub.Domain.Entities;
using LearnHub.Domain.Enums;
using LearnHub.Infrastructure.Persistence;

namespace LearnHub.Tests.Infrastructure;

/// <summary>Фікстури: створюють потрібні для тесту записи напряму в БД.</summary>
public static class TestData
{
    public static async Task<User> UserAsync(this AppDbContext db, UserRole role)
    {
        var user = new User
        {
            Id = Guid.NewGuid(),
            Email = $"{role.ToString().ToLowerInvariant()}-{Guid.NewGuid():N}@test.local",
            FullName = $"Test {role}",
            Role = role,
            CreatedAt = DateTime.UtcNow,
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    public static async Task<Course> CourseAsync(this AppDbContext db, Guid teacherId, int lessons = 2, bool published = true, string? category = null)
    {
        var course = new Course
        {
            Id = Guid.NewGuid(),
            Title = $"Course {Guid.NewGuid():N}"[..20],
            Description = "test",
            Category = category ?? "testing",
            IsPublished = published,
            TeacherId = teacherId,
            CreatedAt = DateTime.UtcNow,
        };
        for (var i = 1; i <= lessons; i++)
        {
            course.Lessons.Add(new Lesson { Id = Guid.NewGuid(), Title = $"Lesson {i}", Content = "c", Order = i, CreatedAt = DateTime.UtcNow });
        }

        db.Courses.Add(course);
        await db.SaveChangesAsync();
        return course;
    }
}
