using System.ComponentModel.DataAnnotations;

namespace LearnHub.Application.Quizzes;

public sealed record CreateQuestionRequest(
    [Required, StringLength(1000, MinimumLength = 3)] string Text,
    [Required, MinLength(2), MaxLength(6)] List<string> Options,
    [Range(0, 5)] int CorrectOptionIndex);

public sealed record CreateQuizRequest(
    [Required, StringLength(200, MinimumLength = 3)] string Title,
    [Range(1, 100)] int PassingScore,
    [Required, MinLength(1), MaxLength(50)] List<CreateQuestionRequest> Questions);

/// <summary>Питання для студента — без правильної відповіді.</summary>
public sealed record QuestionDto(Guid Id, string Text, IReadOnlyList<string> Options);

public sealed record QuizDto(Guid Id, Guid LessonId, string Title, int PassingScore, IReadOnlyList<QuestionDto> Questions);

public sealed record SubmitQuizRequest(
    [Required] Guid EnrollmentId,
    [Required] List<int> Answers);

public sealed record QuizResultDto(int Correct, int Total, int Score, bool Passed);
