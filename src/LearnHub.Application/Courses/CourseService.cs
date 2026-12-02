using LearnHub.Domain.Common;
using LearnHub.Domain.Entities;
using LearnHub.Domain.Enums;
using LearnHub.Domain.Exceptions;
using LearnHub.Domain.Interfaces;

namespace LearnHub.Application.Courses;

public sealed class CourseService(
    ICourseRepository courses,
    ILessonRepository lessons,
    IEnrollmentRepository enrollments,
    IUserRepository users,
    TimeProvider clock) : ICourseService
{
    public async Task<PagedResult<CourseListItemDto>> SearchAsync(CourseQuery query, CancellationToken ct = default)
    {
        var page = await courses.SearchAsync(query.ToFilter(), ct);

        var items = new List<CourseListItemDto>();
        foreach (var c in page.Items)
        {
            // Для кожного курсу окремо дотягуємо викладача та лічильники.
            var teacher = await users.GetByIdAsync(c.TeacherId, ct);
            var lessonCount = await lessons.CountByCourseAsync(c.Id, ct);
            var studentCount = await enrollments.CountByCourseAsync(c.Id, ct);
            items.Add(new CourseListItemDto(
                c.Id, c.Title, c.Category, c.IsPublished, c.TeacherId,
                teacher?.FullName ?? string.Empty, lessonCount, studentCount, c.CreatedAt));
        }

        return new PagedResult<CourseListItemDto>(items, page.Page, page.PageSize, page.TotalCount);
    }

    public async Task<CourseDetailsDto> GetAsync(Guid id, CancellationToken ct = default)
    {
        var course = await courses.GetWithLessonsAsync(id, ct)
            ?? throw NotFoundException.For("Course", id);
        return ToDetails(course);
    }

    public async Task<CourseDetailsDto> CreateAsync(CreateCourseRequest request, CancellationToken ct = default)
    {
        var teacher = await users.GetByIdAsync(request.TeacherId, ct)
            ?? throw NotFoundException.For("User", request.TeacherId);
        if (teacher.Role is not (UserRole.Teacher or UserRole.Admin))
        {
            throw new BusinessRuleException("Only a teacher or admin can own a course.");
        }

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
