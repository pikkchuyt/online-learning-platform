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

    public const string DemoPassword = "Passw0rd!";

    public static async Task SeedAsync(AppDbContext db, CancellationToken ct = default)
    {
        if (await db.Users.AnyAsync(ct))
        {
            return;
        }

        var now = DateTime.UtcNow;

        // Демо-пароль для всіх сид-користувачів (лише Development). Зберігається тільки bcrypt-хеш.
        var demoHash = new Auth.BcryptPasswordHasher().Hash(DemoPassword);
        db.Users.AddRange(
            new User { Id = AdminId, Email = "admin@learnhub.local", FullName = "Адміністратор", Role = UserRole.Admin, CreatedAt = now },
            new User { Id = TeacherId, Email = "teacher@learnhub.local", FullName = "Іван Викладач", Role = UserRole.Teacher, CreatedAt = now },
            new User { Id = StudentId, Email = "student@learnhub.local", FullName = "Олена Студентка", Role = UserRole.Student, CreatedAt = now });

        var teacher2 = new User { Id = Guid.NewGuid(), Email = "teacher2@learnhub.local", FullName = "Марія Методистка", Role = UserRole.Teacher, CreatedAt = now };
        db.Users.Add(teacher2);

        var students = Enumerable.Range(1, 5)
            .Select(i => new User { Id = Guid.NewGuid(), Email = $"student{i}@learnhub.local", FullName = $"Студент {i}", Role = UserRole.Student, CreatedAt = now })
            .ToList();
        db.Users.AddRange(students);

        string[] categories = ["programming", "databases", "design", "math"];
        for (var i = 1; i <= 24; i++)
        {
            var course = new Course
            {
                Id = Guid.NewGuid(),
                Title = i == 1 ? "Основи C#" : $"Курс №{i:00}",
                Description = $"Демонстраційний курс {i}",
                Category = categories[i % categories.Length],
                IsPublished = i % 5 != 0,
                TeacherId = i % 2 == 0 ? TeacherId : teacher2.Id,
                CreatedAt = now.AddDays(-i),
            };

            for (var order = 1; order <= 2 + (i % 4); order++)
            {
                course.Lessons.Add(new Lesson { Id = Guid.NewGuid(), Title = $"Урок {order}", Content = $"Матеріал уроку {order}.", Order = order, CreatedAt = now });
            }

            if (course.IsPublished)
            {
                foreach (var st in students.Take(i % 6))
                {
                    course.Enrollments.Add(new Enrollment { Id = Guid.NewGuid(), StudentId = st.Id, EnrolledAt = now });
                }
            }

            db.Courses.Add(course);
        }

        foreach (var user in db.ChangeTracker.Entries<User>().Select(e => e.Entity))
        {
            user.PasswordHash = demoHash;
        }

        await db.SaveChangesAsync(ct);
    }
}
