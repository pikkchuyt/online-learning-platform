namespace LearnHub.Application.Courses;

/// <summary>Бізнес-логіка роботи з курсами (шар між контролером і репозиторієм).</summary>
public interface ICourseService
{
    Task<IReadOnlyList<CourseDto>> GetAllAsync(CancellationToken ct = default);
    Task<CourseDto?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<CourseDto> CreateAsync(CreateCourseRequest request, CancellationToken ct = default);
}