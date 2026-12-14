using System.Net;
using System.Net.Http.Json;

using LearnHub.Application.Lessons;
using LearnHub.Domain.Enums;
using LearnHub.Tests.Infrastructure;

using Microsoft.EntityFrameworkCore;

namespace LearnHub.Tests;

[Collection(ApiCollection.Name)]
public sealed class LessonsApiTests(LearnHubApiFactory factory)
{
    [Fact]
    public async Task Create_WithoutOrder_AppendsToEnd_AndSavesToDb()
    {
        var (teacher, client) = await factory.CreateUserClientAsync(UserRole.Teacher);
        var courseId = await factory.WithDbAsync(async db => (await db.CourseAsync(teacher.Id, lessons: 2)).Id);

        var response = await client.PostAsJsonAsync(
            $"/api/courses/{courseId}/lessons",
            new CreateLessonRequest("Async/await", "Матеріал уроку", null, null));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.NotNull(response.Headers.Location);
        var lesson = await response.Content.ReadFromJsonAsync<LessonDto>();
        Assert.Equal(3, lesson!.Order);
        Assert.True(await factory.WithDbAsync(db => db.Lessons.AnyAsync(l => l.Id == lesson.Id && l.CourseId == courseId)));
    }

    [Fact]
    public async Task Create_WithTakenOrder_Returns409_AndDoesNotInsert()
    {
        var (teacher, client) = await factory.CreateUserClientAsync(UserRole.Teacher);
        var courseId = await factory.WithDbAsync(async db => (await db.CourseAsync(teacher.Id, lessons: 2)).Id);

        var response = await client.PostAsJsonAsync(
            $"/api/courses/{courseId}/lessons",
            new CreateLessonRequest("Duplicate order", "x", null, 1));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(2, await factory.WithDbAsync(db => db.Lessons.CountAsync(l => l.CourseId == courseId)));
    }

    [Fact]
    public async Task Create_InForeignCourse_Returns403()
    {
        var owner = await factory.WithDbAsync(db => db.UserAsync(UserRole.Teacher));
        var courseId = await factory.WithDbAsync(async db => (await db.CourseAsync(owner.Id)).Id);
        var otherTeacher = await factory.CreateClientAsAsync(UserRole.Teacher);

        var response = await otherTeacher.PostAsJsonAsync(
            $"/api/courses/{courseId}/lessons",
            new CreateLessonRequest("Not mine", "x", null, null));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task GetByCourse_ReturnsLessonsOrdered()
    {
        var teacher = await factory.WithDbAsync(db => db.UserAsync(UserRole.Teacher));
        var courseId = await factory.WithDbAsync(async db => (await db.CourseAsync(teacher.Id, lessons: 3)).Id);
        var client = await factory.CreateClientAsAsync(UserRole.Student);

        var lessons = await client.GetFromJsonAsync<List<LessonDto>>($"/api/courses/{courseId}/lessons");

        Assert.Equal([1, 2, 3], lessons!.Select(l => l.Order));
    }

    [Fact]
    public async Task Update_ChangesFields_AndDelete_RemovesLesson()
    {
        var (teacher, client) = await factory.CreateUserClientAsync(UserRole.Teacher);
        var lessonId = await factory.WithDbAsync(async db => (await db.CourseAsync(teacher.Id, lessons: 1)).Lessons.Single().Id);

        var update = await client.PutAsJsonAsync(
            $"/api/lessons/{lessonId}",
            new UpdateLessonRequest("Оновлена назва", "Новий зміст", null, 5));
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        var fetched = await client.GetFromJsonAsync<LessonDto>($"/api/lessons/{lessonId}");
        Assert.Equal("Оновлена назва", fetched!.Title);
        Assert.Equal(5, fetched.Order);

        var delete = await client.DeleteAsync($"/api/lessons/{lessonId}");
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        Assert.False(await factory.WithDbAsync(db => db.Lessons.AnyAsync(l => l.Id == lessonId)));
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/lessons/{lessonId}")).StatusCode);
    }

    [Fact]
    public async Task Create_InvalidBody_Returns400ValidationProblem()
    {
        var (teacher, client) = await factory.CreateUserClientAsync(UserRole.Teacher);
        var courseId = await factory.WithDbAsync(async db => (await db.CourseAsync(teacher.Id)).Id);

        var response = await client.PostAsJsonAsync(
            $"/api/courses/{courseId}/lessons",
            new CreateLessonRequest("x", "", "not-a-url", 0));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("errors", body, StringComparison.Ordinal);
    }
}
