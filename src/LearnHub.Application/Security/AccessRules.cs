using LearnHub.Domain.Entities;
using LearnHub.Domain.Exceptions;

namespace LearnHub.Application.Security;

/// <summary>Перевірки належності ресурсу (ownership), спільні для сервісів.</summary>
public static class AccessRules
{
    /// <summary>Чи може користувач змінювати курс: власник-викладач або адміністратор.</summary>
    public static bool CanManage(this ICurrentUser user, Course course) =>
        user.Has(Permissions.CoursesManageAny)
        || (user.Has(Permissions.CoursesManageOwn) && course.TeacherId == user.Id);

    public static void EnsureCanManage(this ICurrentUser user, Course course)
    {
        if (!user.CanManage(course))
        {
            throw new ForbiddenException("Only the course teacher or an administrator can modify this course.");
        }
    }

    /// <summary>Неопублікований курс «не існує» для сторонніх — 404, щоб не розкривати чернетки.</summary>
    public static void EnsureVisible(this ICurrentUser user, Course course)
    {
        if (!course.IsPublished && !user.CanManage(course))
        {
            throw NotFoundException.For("Course", course.Id);
        }
    }

    /// <summary>Читати запис/прогрес: сам студент, викладач курсу або адміністратор.</summary>
    public static void EnsureCanRead(this ICurrentUser user, Enrollment enrollment, Course course)
    {
        if (enrollment.StudentId != user.Id && !user.CanManage(course) && !user.Has(Permissions.ProgressReadAny))
        {
            throw new ForbiddenException("You can access only your own enrollments.");
        }
    }

    /// <summary>Змінювати прогрес (проходити уроки, тести) може лише сам студент.</summary>
    public static void EnsureOwner(this ICurrentUser user, Enrollment enrollment)
    {
        if (enrollment.StudentId != user.Id)
        {
            throw new ForbiddenException("Only the enrolled student can do this.");
        }
    }
}
