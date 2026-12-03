using LearnHub.Application.Security;
using LearnHub.Domain.Common;
using LearnHub.Domain.Entities;
using LearnHub.Domain.Exceptions;
using LearnHub.Domain.Interfaces;
using LearnHub.Domain.Queries;

namespace LearnHub.Application.Courses;

public sealed class CourseService(
    ICourseRepository courses,
    IEnrollmentRepository enrollments,
    IUserRepository users,
    ICurrentUser currentUser,
    TimeProvider clock) : ICourseService
{
    public async Task<PagedResult<CourseListItemDto>> SearchAsync(CourseQuery query, CancellationToken ct = default)
    {
        // Анонім і студент бачать лише опубліковані курси, викладач — ще й власні чернетки, адмін — усе.
        var filter = query.ToFilter() with
        {
            DraftsOf = currentUser.Has(Permissions.CoursesManageAny) ? CourseFilter.AllDrafts
                : currentUser.Has(Permissions.CoursesManageOwn) ? currentUser.Id
                : null,
        };

        var page = await courses.SearchAsync(filter, ct);
        var items = page.Items
            .Select(c => new CourseListItemDto(
                c.Id, c.Title, c.Category, c.IsPublished, c.TeacherId,
                c.TeacherName, c.LessonCount, c.StudentCount, c.CreatedAt))
            .ToList();

        return new PagedResult<CourseListItemDto>(items, page.Page, page.PageSize, page.TotalCount);
    }

    public async Task<CourseDetailsDto> GetAsync(Guid id, CancellationToken ct = default)
    {
        var course = await courses.GetWithLessonsAsync(id, ct)
            ?? throw NotFoundException.For("Course", id);
        currentUser.EnsureVisible(course);
        return ToDetails(course);
    }

    public async Task<CourseDetailsDto> CreateAsync(CreateCourseRequest request, CancellationToken ct = default)
    {
        // Власник курсу — завжди той, хто його створює (з токена), а не значення з тіла запиту.
        var teacher = await users.GetByIdAsync(currentUser.Id, ct)
            ?? throw new UnauthorizedException("User no longer exists.");

        var course = new Course
        {
            Id = Guid.NewGuid(),
            Title = request.Title.Trim(),
            Description = request.Description?.Trim() ?? string.Empty,
            Category = request.Category.Trim().ToLowerInvariant(),
            TeacherId = teacher.Id,
            Teacher = teacher,
            CreatedAt = clock.GetUtcNow().UtcDateTime,
        };

        await courses.AddAsync(course, ct);
        await courses.SaveChangesAsync(ct);
        return ToDetails(course);
    }

    public async Task<CourseDetailsDto> UpdateAsync(Guid id, UpdateCourseRequest request, CancellationToken ct = default)
    {
        var course = await courses.GetWithLessonsAsync(id, ct)
            ?? throw NotFoundException.For("Course", id);
        currentUser.EnsureVisible(course);
        currentUser.EnsureCanManage(course);

        if (request.IsPublished && course.Lessons.Count == 0)
        {
            throw new BusinessRuleException("A course without lessons cannot be published.");
        }

        course.Title = request.Title.Trim();
        course.Description = request.Description?.Trim() ?? string.Empty;
        course.Category = request.Category.Trim().ToLowerInvariant();
        course.IsPublished = request.IsPublished;

        await courses.SaveChangesAsync(ct);
        return ToDetails(course);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct = default)
    {
        var course = await courses.GetByIdAsync(id, ct)
            ?? throw NotFoundException.For("Course", id);
        currentUser.EnsureVisible(course);
        currentUser.EnsureCanManage(course);

        if (await enrollments.CountByCourseAsync(id, ct) > 0)
        {
            throw new ConflictException("Course has enrolled students and cannot be deleted. Unpublish it instead.");
        }

        courses.Remove(course);
        await courses.SaveChangesAsync(ct);
    }

    private static CourseDetailsDto ToDetails(Course c) => new(
        c.Id,
        c.Title,
        c.Description,
        c.Category,
        c.IsPublished,
        c.CreatedAt,
        new TeacherDto(c.TeacherId, c.Teacher?.FullName ?? string.Empty, c.Teacher?.Email ?? string.Empty),
        [.. c.Lessons.OrderBy(l => l.Order).Select(l => new LessonSummaryDto(l.Id, l.Title, l.Order))]);
}
