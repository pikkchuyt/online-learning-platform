using System.Net;
using System.Net.Http.Json;

using LearnHub.Application.Enrollments;
using LearnHub.Application.Quizzes;
using LearnHub.Domain.Enums;
using LearnHub.Tests.Infrastructure;

using Microsoft.EntityFrameworkCore;

namespace LearnHub.Tests;

[Collection(ApiCollection.Name)]
public sealed class QuizzesApiTests(LearnHubApiFactory factory)
{
    private static CreateQuizRequest TwoQuestionQuiz(int passingScore = 50) => new(
        "Перевірка знань",
        passingScore,
        [
            new CreateQuestionRequest("Який код стану означає «створено»?", ["200", "201", "204"], 1),
            new CreateQuestionRequest("Що повертає 404?", ["не знайдено", "заборонено"], 0),
        ]);

    [Fact]
    public async Task Create_ReturnsQuizWithoutCorrectAnswers_AndSavesQuestions()
    {
        var (teacher, client) = await factory.CreateUserClientAsync(UserRole.Teacher);
        var lessonId = await factory.WithDbAsync(async db => (await db.CourseAsync(teacher.Id, lessons: 1)).Lessons.Single().Id);

        var response = await client.PostAsJsonAsync($"/api/lessons/{lessonId}/quizzes", TwoQuestionQuiz());

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var json = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("correctOptionIndex", json, StringComparison.OrdinalIgnoreCase);
        var quiz = await response.Content.ReadFromJsonAsync<QuizDto>();
        Assert.Equal(2, quiz!.Questions.Count);
        Assert.Equal(2, await factory.WithDbAsync(db => db.Quizzes.Where(q => q.Id == quiz.Id).SelectMany(q => q.Questions).CountAsync()));

        var fetched = await client.GetFromJsonAsync<QuizDto>($"/api/quizzes/{quiz.Id}");
        Assert.Equal("Перевірка знань", fetched!.Title);
    }

    [Fact]
    public async Task Create_CorrectIndexOutOfRange_Returns422()
    {
        var (teacher, client) = await factory.CreateUserClientAsync(UserRole.Teacher);
        var lessonId = await factory.WithDbAsync(async db => (await db.CourseAsync(teacher.Id, lessons: 1)).Lessons.Single().Id);
        var request = new CreateQuizRequest("Bad quiz", 50, [new CreateQuestionRequest("Питання без відповіді?", ["a", "b"], 3)]);

        var response = await client.PostAsJsonAsync($"/api/lessons/{lessonId}/quizzes", request);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.False(await factory.WithDbAsync(db => db.Quizzes.AnyAsync(q => q.LessonId == lessonId)));
    }

    [Fact]
    public async Task Create_AsStudent_Returns403()
    {
        var teacher = await factory.WithDbAsync(db => db.UserAsync(UserRole.Teacher));
        var lessonId = await factory.WithDbAsync(async db => (await db.CourseAsync(teacher.Id, lessons: 1)).Lessons.Single().Id);
        var student = await factory.CreateClientAsAsync(UserRole.Student);

        var response = await student.PostAsJsonAsync($"/api/lessons/{lessonId}/quizzes", TwoQuestionQuiz());

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Submit_PassingAnswers_CompletesLessonWithScore()
    {
        var (teacher, teacherClient) = await factory.CreateUserClientAsync(UserRole.Teacher);
        var course = await factory.WithDbAsync(db => db.CourseAsync(teacher.Id, lessons: 2));
        var lessonId = course.Lessons.OrderBy(l => l.Order).First().Id;
        var quiz = await (await teacherClient.PostAsJsonAsync($"/api/lessons/{lessonId}/quizzes", TwoQuestionQuiz(passingScore: 50)))
            .Content.ReadFromJsonAsync<QuizDto>();
        var student = await factory.CreateClientAsAsync(UserRole.Student);
        var enrollment = await (await student.PostAsync($"/api/courses/{course.Id}/enrollments", null))
            .Content.ReadFromJsonAsync<EnrollmentDto>();

        var response = await student.PostAsJsonAsync(
            $"/api/quizzes/{quiz!.Id}/submit",
            new SubmitQuizRequest(enrollment!.Id, [1, 1]));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<QuizResultDto>();
        Assert.Equal(1, result!.Correct);
        Assert.Equal(50, result.Score);
        Assert.True(result.Passed);
        var score = await factory.WithDbAsync(db => db.Set<Domain.Entities.LessonProgress>()
            .Where(p => p.EnrollmentId == enrollment.Id && p.LessonId == lessonId)
            .Select(p => p.QuizScore)
            .SingleAsync());
        Assert.Equal(50, score);
    }

    [Fact]
    public async Task Submit_FailingOrWrongCount_DoesNotRecordProgress()
    {
        var (teacher, teacherClient) = await factory.CreateUserClientAsync(UserRole.Teacher);
        var course = await factory.WithDbAsync(db => db.CourseAsync(teacher.Id, lessons: 1));
        var lessonId = course.Lessons.Single().Id;
        var quiz = await (await teacherClient.PostAsJsonAsync($"/api/lessons/{lessonId}/quizzes", TwoQuestionQuiz(passingScore: 100)))
            .Content.ReadFromJsonAsync<QuizDto>();
        var student = await factory.CreateClientAsAsync(UserRole.Student);
        var enrollment = await (await student.PostAsync($"/api/courses/{course.Id}/enrollments", null))
            .Content.ReadFromJsonAsync<EnrollmentDto>();

        var failed = await student.PostAsJsonAsync($"/api/quizzes/{quiz!.Id}/submit", new SubmitQuizRequest(enrollment!.Id, [0, 0]));
        var wrongCount = await student.PostAsJsonAsync($"/api/quizzes/{quiz.Id}/submit", new SubmitQuizRequest(enrollment.Id, [1]));

        Assert.False((await failed.Content.ReadFromJsonAsync<QuizResultDto>())!.Passed);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, wrongCount.StatusCode);
        Assert.False(await factory.WithDbAsync(db => db.Set<Domain.Entities.LessonProgress>().AnyAsync(p => p.EnrollmentId == enrollment.Id)));
    }

    [Fact]
    public async Task Delete_ByOwner_Returns204_AndRemovesQuiz()
    {
        var (teacher, client) = await factory.CreateUserClientAsync(UserRole.Teacher);
        var lessonId = await factory.WithDbAsync(async db => (await db.CourseAsync(teacher.Id, lessons: 1)).Lessons.Single().Id);
        var quiz = await (await client.PostAsJsonAsync($"/api/lessons/{lessonId}/quizzes", TwoQuestionQuiz()))
            .Content.ReadFromJsonAsync<QuizDto>();

        var response = await client.DeleteAsync($"/api/quizzes/{quiz!.Id}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.False(await factory.WithDbAsync(db => db.Quizzes.AnyAsync(q => q.Id == quiz.Id)));
    }
}
