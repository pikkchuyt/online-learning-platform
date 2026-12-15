using LearnHub.Domain.Enums;

namespace LearnHub.Application.Security;

/// <summary>
/// Дозволи (authorities). Policy на endpoint-і перевіряє, чи має роль дозвіл на ДІЮ;
/// сервіс додатково перевіряє, чи належить РЕСУРС користувачу (Own) або дозвіл Any.
/// </summary>
public static class Permissions
{
    public const string CoursesCreate = "courses.create";
    public const string CoursesManageOwn = "courses.manage.own";
    public const string CoursesManageAny = "courses.manage.any";
    public const string Enroll = "enrollments.create";
    public const string ProgressReadAny = "progress.read.any";
    public const string UsersManage = "users.manage";

    public static readonly string[] All =
        [CoursesCreate, CoursesManageOwn, CoursesManageAny, Enroll, ProgressReadAny, UsersManage];

    public static IReadOnlySet<string> ForRole(UserRole role) => role switch
    {
        UserRole.Admin => new HashSet<string> { CoursesCreate, CoursesManageAny, ProgressReadAny, UsersManage },
        UserRole.Teacher => new HashSet<string> { CoursesCreate, CoursesManageOwn },
        UserRole.Student => new HashSet<string> { Enroll },
        _ => new HashSet<string>(),
    };

    public static bool Has(this ICurrentUser user, string permission) =>
        user.Role is { } role && ForRole(role).Contains(permission);
}
