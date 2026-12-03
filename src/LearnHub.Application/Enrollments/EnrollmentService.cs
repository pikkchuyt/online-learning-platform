using LearnHub.Application.Security;
using LearnHub.Domain.Entities;
using LearnHub.Domain.Enums;
using LearnHub.Domain.Exceptions;
using LearnHub.Domain.Interfaces;

namespace LearnHub.Application.Enrollments;

public interface IEnrollmentService
{
    Task<IReadOnlyList<EnrollmentDto>> GetForCourseAsync(Guid courseId, CancellationToken ct = default);
    Task<EnrollmentDto> EnrollAsync(Guid courseId, CancellationToken ct = default);
    Task<IReadOnlyList<EnrollmentProgressDto>> GetMineAsync(CancellationToken ct = default);
    Task<EnrollmentProgressDto> GetProgressAsync(Guid enrollmentId, CancellationToken ct = default);
    Task<EnrollmentProgressDto> CompleteLessonAsync(Guid enrollmentId, CompleteLessonRequest request, CancellationToken ct = default);
    Task CancelAsync(Guid enrollmentId, CancellationToken ct = default);
}

public sealed class EnrollmentService(
    IEnrollmentRepository enrollments,
    ICourseRepository courses,
    ILessonRepository lessons,
    IUserRepository users,
    ICurrentUser currentUser,
    TimeProvider clock) : IEnrollmentService
{
    public async Task<IReadOnlyList<EnrollmentDto>> GetForCourseAsync(Guid courseId, CancellationToken ct = default)
    {
        var course = await courses.GetByIdAsync(courseId, ct) ?? throw NotFoundException.For("Course", courseId);
        currentUser.EnsureVisible(course);
        currentUser.EnsureCanManage(course); // список студентів бачить лише викладач курсу або адмін

        var list = await enrollments.GetForCourseAsync(courseId, ct);
        return [.. list.Select(ToDto)];
    }

    public async Task<IReadOnlyList<EnrollmentProgressDto>> GetMineAsync(CancellationToken ct = default)
    {
        var list = await enrollments.GetForStudentAsync(currentUser.Id, ct);
        return [.. list.Select(ToProgress)];
    }

    public async Task<EnrollmentDto> EnrollAsync(Guid courseId, CancellationToken ct = default)
    {
        var course = await courses.GetByIdAsync(courseId, ct) ?? throw NotFoundException.For("Course", courseId);
        currentUser.EnsureVisible(course);

        // Студент записує лише себе: Id береться з токена, а не з тіла запиту.
        var student = await users.GetByIdAsync(currentUser.Id, ct)
            ?? throw new UnauthorizedException("User no longer exists.");

        if (!course.IsPublished)
        {
            throw new BusinessRuleException("Cannot enroll in an unpublished course.");
        }

        if (student.Role != UserRole.Student)
        {
            throw new BusinessRuleException("Only students can enroll in courses.");
        }

        if (await enrollments.ExistsAsync(courseId, student.Id, ct))
        {
            throw new ConflictException("Student is already enrolled in this course.");
        }

        var enrollment = new Enrollment
        {
            Id = Guid.NewGuid(),
            CourseId = courseId,
            StudentId = student.Id,
            Student = student,
            EnrolledAt = clock.GetUtcNow().UtcDateTime,
        };
        await enrollments.AddAsync(enrollment, ct);
        await enrollments.SaveChangesAsync(ct);
        return ToDto(enrollment);
    }

    public async Task<EnrollmentProgressDto> GetProgressAsync(Guid enrollmentId, CancellationToken ct = default)
    {
        var enrollment = await enrollments.GetWithProgressAsync(enrollmentId, ct)
            ?? throw NotFoundException.For("Enrollment", enrollmentId);
        currentUser.EnsureCanRead(enrollment, enrollment.Course!);
        return ToProgress(enrollment);
    }

    public async Task<EnrollmentProgressDto> CompleteLessonAsync(
        Guid enrollmentId, CompleteLessonRequest request, CancellationToken ct = default)
    {
        var enrollment = await enrollments.GetWithProgressAsync(enrollmentId, ct)
            ?? throw NotFoundException.For("Enrollment", enrollmentId);
        currentUser.EnsureOwner(enrollment);
        var lesson = await lessons.GetByIdAsync(request.LessonId, ct)
            ?? throw NotFoundException.For("Lesson", request.LessonId);

        ProgressRules.RecordCompletion(enrollment, lesson, null, clock.GetUtcNow().UtcDateTime);
        await enrollments.SaveChangesAsync(ct);
        return ToProgress(enrollment);
    }

    public async Task CancelAsync(Guid enrollmentId, CancellationToken ct = default)
    {
        var enrollment = await enrollments.GetWithProgressAsync(enrollmentId, ct)
            ?? throw NotFoundException.For("Enrollment", enrollmentId);
        if (enrollment.StudentId != currentUser.Id && !currentUser.CanManage(enrollment.Course!))
        {
            throw new ForbiddenException("You can cancel only your own enrollment.");
        }

        enrollments.Remove(enrollment);
        await enrollments.SaveChangesAsync(ct);
    }

    private static EnrollmentDto ToDto(Enrollment e) =>
        new(e.Id, e.CourseId, e.StudentId, e.Student?.FullName ?? string.Empty, e.Status.ToString(), e.EnrolledAt);

    internal static EnrollmentProgressDto ToProgress(Enrollment e)
    {
        var total = e.Course?.Lessons.Count ?? 0;
        var done = e.Progress.Count;
        return new EnrollmentProgressDto(
            e.Id,
            e.CourseId,
            e.Course?.Title ?? string.Empty,
            e.StudentId,
            e.Status.ToString(),
            total,
            done,
            total == 0 ? 0 : Math.Round(done * 100.0 / total, 1),
            [.. e.Progress
                .OrderBy(p => p.CompletedAt)
                .Select(p => new CompletedLessonDto(p.LessonId, p.Lesson?.Title ?? string.Empty, p.CompletedAt, p.QuizScore))]);
    }
}

/// <summary>Спільні правила фіксації прогресу (урок / тест).</summary>
internal static class ProgressRules
{
    public static void RecordCompletion(Enrollment enrollment, Lesson lesson, int? quizScore, DateTime now)
    {
        if (enrollment.Status == EnrollmentStatus.Cancelled)
        {
            throw new BusinessRuleException("Enrollment is cancelled.");
        }

        if (lesson.CourseId != enrollment.CourseId)
        {
            throw new BusinessRuleException("Lesson does not belong to the enrolled course.");
        }

        var existing = enrollment.Progress.FirstOrDefault(p => p.LessonId == lesson.Id);
        if (existing is not null)
        {
            if (quizScore is null)
            {
                throw new ConflictException("Lesson is already completed.");
            }

            existing.QuizScore = Math.Max(existing.QuizScore ?? 0, quizScore.Value);
            return;
        }

        enrollment.Progress.Add(new LessonProgress
        {
            Id = Guid.NewGuid(),
            EnrollmentId = enrollment.Id,
            LessonId = lesson.Id,
            Lesson = lesson,
            CompletedAt = now,
            QuizScore = quizScore,
        });

        var total = enrollment.Course?.Lessons.Count ?? 0;
        if (total > 0 && enrollment.Progress.Count >= total)
        {
            enrollment.Status = EnrollmentStatus.Completed;
        }
    }
}
