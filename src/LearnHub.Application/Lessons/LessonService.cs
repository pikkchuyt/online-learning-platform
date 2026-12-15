using LearnHub.Application.Security;
using LearnHub.Domain.Entities;
using LearnHub.Domain.Exceptions;
using LearnHub.Domain.Interfaces;

namespace LearnHub.Application.Lessons;

public interface ILessonService
{
    Task<IReadOnlyList<LessonDto>> GetByCourseAsync(Guid courseId, CancellationToken ct = default);
    Task<LessonDto> GetAsync(Guid id, CancellationToken ct = default);
    Task<LessonDto> CreateAsync(Guid courseId, CreateLessonRequest request, CancellationToken ct = default);
    Task<LessonDto> UpdateAsync(Guid id, UpdateLessonRequest request, CancellationToken ct = default);
    Task DeleteAsync(Guid id, CancellationToken ct = default);
}

public sealed class LessonService(
    ILessonRepository lessons,
    ICourseRepository courses,
    ICurrentUser currentUser,
    TimeProvider clock) : ILessonService
{
    public async Task<IReadOnlyList<LessonDto>> GetByCourseAsync(Guid courseId, CancellationToken ct = default)
    {
        currentUser.EnsureVisible(await LoadCourseAsync(courseId, ct));
        var list = await lessons.GetByCourseAsync(courseId, ct);
        return [.. list.Select(ToDto)];
    }

    public async Task<LessonDto> GetAsync(Guid id, CancellationToken ct = default)
    {
        var lesson = await lessons.GetByIdAsync(id, ct) ?? throw NotFoundException.For("Lesson", id);
        currentUser.EnsureVisible(await LoadCourseAsync(lesson.CourseId, ct));
        return ToDto(lesson);
    }

    public async Task<LessonDto> CreateAsync(Guid courseId, CreateLessonRequest request, CancellationToken ct = default)
    {
        var course = await LoadCourseAsync(courseId, ct);
        currentUser.EnsureVisible(course);
        currentUser.EnsureCanManage(course);

        var order = request.Order ?? await lessons.GetMaxOrderAsync(courseId, ct) + 1;
        if (await lessons.OrderTakenAsync(courseId, order, null, ct))
        {
            throw new ConflictException($"Lesson with order {order} already exists in this course.");
        }

        var lesson = new Lesson
        {
            Id = Guid.NewGuid(),
            CourseId = courseId,
            Title = request.Title.Trim(),
            Content = request.Content,
            VideoUrl = request.VideoUrl,
            Order = order,
            CreatedAt = clock.GetUtcNow().UtcDateTime,
        };
        await lessons.AddAsync(lesson, ct);
        await lessons.SaveChangesAsync(ct);
        return ToDto(lesson);
    }

    public async Task<LessonDto> UpdateAsync(Guid id, UpdateLessonRequest request, CancellationToken ct = default)
    {
        var lesson = await lessons.GetByIdAsync(id, ct) ?? throw NotFoundException.For("Lesson", id);
        var course = await LoadCourseAsync(lesson.CourseId, ct);
        currentUser.EnsureVisible(course);
        currentUser.EnsureCanManage(course);

        if (await lessons.OrderTakenAsync(lesson.CourseId, request.Order, id, ct))
        {
            throw new ConflictException($"Lesson with order {request.Order} already exists in this course.");
        }

        lesson.Title = request.Title.Trim();
        lesson.Content = request.Content;
        lesson.VideoUrl = request.VideoUrl;
        lesson.Order = request.Order;
        await lessons.SaveChangesAsync(ct);
        return ToDto(lesson);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct = default)
    {
        var lesson = await lessons.GetByIdAsync(id, ct) ?? throw NotFoundException.For("Lesson", id);
        var course = await LoadCourseAsync(lesson.CourseId, ct);
        currentUser.EnsureVisible(course);
        currentUser.EnsureCanManage(course);

        lessons.Remove(lesson);
        await lessons.SaveChangesAsync(ct);
    }

    private async Task<Course> LoadCourseAsync(Guid courseId, CancellationToken ct) =>
        await courses.GetByIdAsync(courseId, ct) ?? throw NotFoundException.For("Course", courseId);

    private static LessonDto ToDto(Lesson l) =>
        new(l.Id, l.CourseId, l.Title, l.Content, l.VideoUrl, l.Order, l.CreatedAt);
}
