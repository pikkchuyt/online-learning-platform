using LearnHub.Domain.Entities;
using LearnHub.Domain.Enums;

using Microsoft.EntityFrameworkCore;

namespace LearnHub.Infrastructure.Persistence;

/// <summary>Початкові дані для локальної розробки (лише Development).</summary>
public static class DbSeeder
{
    public static readonly Guid AdminId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    public static readonly Guid TeacherId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    public static readonly Guid StudentId = Guid.Parse("33333333-3333-3333-3333-333333333333");

    public static async Task SeedAsync(AppDbContext db, CancellationToken ct = default)
    {
        if (await db.Users.AnyAsync(ct))
        {
            return;
        }

        var now = DateTime.UtcNow;
        db.Users.AddRange(
            new User { Id = AdminId, Email = "admin@learnhub.local", FullName = "Адміністратор", Role = UserRole.Admin, CreatedAt = now },
            new User { Id = TeacherId, Email = "teacher@learnhub.local", FullName = "Іван Викладач", Role = UserRole.Teacher, CreatedAt = now },
            new User { Id = StudentId, Email = "student@learnhub.local", FullName = "Олена Студентка", Role = UserRole.Student, CreatedAt = now });

        var course = new Course
        {
            Id = Guid.NewGuid(),
            Title = "Основи C#",
            Description = "Вступний курс з мови C# та платформи .NET",
            Category = "programming",
            IsPublished = true,
            TeacherId = TeacherId,
            CreatedAt = now,
        };
        course.Lessons.Add(new Lesson { Id = Guid.NewGuid(), Title = "Змінні та типи", Content = "Типи значень і посилань.", Order = 1, CreatedAt = now });
        course.Lessons.Add(new Lesson { Id = Guid.NewGuid(), Title = "Умови та цикли", Content = "if, switch, for, foreach.", Order = 2, CreatedAt = now });
        db.Courses.Add(course);

        await db.SaveChangesAsync(ct);
    }
}