using LearnHub.Application.Enrollments;
using LearnHub.Application.Security;
using LearnHub.Domain.Entities;
using LearnHub.Domain.Exceptions;
using LearnHub.Domain.Interfaces;

namespace LearnHub.Application.Quizzes;

public interface IQuizService
{
    Task<QuizDto> GetAsync(Guid id, CancellationToken ct = default);
    Task<QuizDto> CreateAsync(Guid lessonId, CreateQuizRequest request, CancellationToken ct = default);
    Task DeleteAsync(Guid id, CancellationToken ct = default);
    Task<QuizResultDto> SubmitAsync(Guid quizId, SubmitQuizRequest request, CancellationToken ct = default);
}

public sealed class QuizService(
    IQuizRepository quizzes,
    ILessonRepository lessons,
    IEnrollmentRepository enrollments,
    ICourseRepository courses,
    ICurrentUser currentUser,
    TimeProvider clock) : IQuizService
{
    public async Task<QuizDto> GetAsync(Guid id, CancellationToken ct = default)
    {
        var quiz = await quizzes.GetWithQuestionsAsync(id, ct) ?? throw NotFoundException.For("Quiz", id);
        currentUser.EnsureVisible(await LoadCourseAsync(quiz.Lesson!.CourseId, ct));
        return ToDto(quiz);
    }

    public async Task<QuizDto> CreateAsync(Guid lessonId, CreateQuizRequest request, CancellationToken ct = default)
    {
        var lesson = await lessons.GetByIdAsync(lessonId, ct) ?? throw NotFoundException.For("Lesson", lessonId);
        var course = await LoadCourseAsync(lesson.CourseId, ct);
        currentUser.EnsureVisible(course);
        currentUser.EnsureCanManage(course);

        for (var i = 0; i < request.Questions.Count; i++)
        {
            var q = request.Questions[i];
            if (q.CorrectOptionIndex >= q.Options.Count)
            {
                throw new BusinessRuleException($"Question #{i + 1}: correctOptionIndex is out of range.");
            }
        }

        var quiz = new Quiz
        {
            Id = Guid.NewGuid(),
            LessonId = lessonId,
            Title = request.Title.Trim(),
            PassingScore = request.PassingScore,
            Questions = [.. request.Questions.Select((q, i) => new QuizQuestion
            {
                Id = Guid.NewGuid(),
                Position = i + 1,
                Text = q.Text.Trim(),
                Options = [.. q.Options.Select(o => o.Trim())],
                CorrectOptionIndex = q.CorrectOptionIndex,
            })],
        };
        await quizzes.AddAsync(quiz, ct);
        await quizzes.SaveChangesAsync(ct);
        return ToDto(quiz);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct = default)
    {
        var quiz = await quizzes.GetWithQuestionsAsync(id, ct) ?? throw NotFoundException.For("Quiz", id);
        currentUser.EnsureCanManage(await LoadCourseAsync(quiz.Lesson!.CourseId, ct));
        quizzes.Remove(quiz);
        await quizzes.SaveChangesAsync(ct);
    }

    public async Task<QuizResultDto> SubmitAsync(Guid quizId, SubmitQuizRequest request, CancellationToken ct = default)
    {
        var quiz = await quizzes.GetWithQuestionsAsync(quizId, ct) ?? throw NotFoundException.For("Quiz", quizId);
        var enrollment = await enrollments.GetWithProgressAsync(request.EnrollmentId, ct)
            ?? throw NotFoundException.For("Enrollment", request.EnrollmentId);
        currentUser.EnsureOwner(enrollment);

        var questions = quiz.Questions.OrderBy(q => q.Position).ToList();
        if (request.Answers.Count != questions.Count)
        {
            throw new BusinessRuleException($"Expected {questions.Count} answers, got {request.Answers.Count}.");
        }

        var correct = questions.Where((q, i) => q.CorrectOptionIndex == request.Answers[i]).Count();
        var score = (int)Math.Round(correct * 100.0 / questions.Count);
        var passed = score >= quiz.PassingScore;

        if (passed)
        {
            ProgressRules.RecordCompletion(enrollment, quiz.Lesson!, score, clock.GetUtcNow().UtcDateTime);
            await enrollments.SaveChangesAsync(ct);
        }

        return new QuizResultDto(correct, questions.Count, score, passed);
    }

    private async Task<Domain.Entities.Course> LoadCourseAsync(Guid courseId, CancellationToken ct) =>
        await courses.GetByIdAsync(courseId, ct) ?? throw NotFoundException.For("Course", courseId);

    private static QuizDto ToDto(Quiz q) => new(
        q.Id,
        q.LessonId,
        q.Title,
        q.PassingScore,
        [.. q.Questions.OrderBy(x => x.Position).Select(x => new QuestionDto(x.Id, x.Text, x.Options))]);
}
