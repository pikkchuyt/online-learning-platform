using LearnHub.Domain.Entities;
using LearnHub.Domain.Interfaces;

namespace LearnHub.Application.Courses;

public sealed class CourseService(ICourseRepository courses, IUserRepository users, TimeProvider clock)
    : ICourseService
{
    public async Task<IReadOnlyList<CourseDto>> GetAllAsync(CancellationToken ct = default)
    {
        var list = await courses.GetAllAsync(ct);
        return [.. list.Select(ToDto)];
    }

    public async Task<CourseDto?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        var course = await courses.GetByIdAsync(id, ct);
        return course is null ? null : ToDto(course);
    }

    public async Task<CourseDto> CreateAsync(CreateCourseRequest request, CancellationToken ct = default)
    {
        if (!await users.ExistsAsync(request.TeacherId, ct))
        {
            throw new InvalidOperationException($"Teacher {request.TeacherId} not found.");
        }

        var course = new Course
        {
            Id = Guid.NewGuid(),
            Title = request.Title.Trim(),
            Description = request.Description.Trim(),
            Category = request.Category.Trim(),
            TeacherId = request.TeacherId,
            CreatedAt = clock.GetUtcNow().UtcDateTime,
        };

        await courses.AddAsync(course, ct);
        await courses.SaveChangesAsync(ct);
        return ToDto(course);
    }

    private static CourseDto ToDto(Course c) =>
        new(c.Id, c.Title, c.Description, c.Category, c.IsPublished, c.TeacherId, c.CreatedAt);
}