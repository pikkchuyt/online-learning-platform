using System.Net;
using System.Net.Http.Json;

using LearnHub.Application.Courses;
using LearnHub.Domain.Common;
using LearnHub.Domain.Enums;
using LearnHub.Tests.Infrastructure;

using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LearnHub.Tests;

[Collection(ApiCollection.Name)]
public sealed class CoursesApiTests(LearnHubApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateClientAsAsync().GetAwaiter().GetResult();

    [Fact]
    public async Task CreateCourse_Returns201_AndPersistsRow()
    {
        var teacher = await factory.WithDbAsync(db => db.UserAsync(UserRole.Teacher));

        var response = await _client.PostAsJsonAsync("/api/courses",
            new CreateCourseRequest("Integration testing 101", "xUnit + WebApplicationFactory", "Testing", teacher.Id));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var dto = await response.Content.ReadFromJsonAsync<CourseDetailsDto>();
        Assert.NotNull(response.Headers.Location);
        Assert.Equal(teacher.Id, dto!.Teacher.Id);

        // Стан БД: курс справді збережено, категорію нормалізовано.
        var saved = await factory.WithDbAsync(db => db.Courses.AsNoTracking().SingleAsync(c => c.Id == dto.Id));
        Assert.Equal("testing", saved.Category);
        Assert.False(saved.IsPublished);
    }

    [Fact]
    public async Task CreateCourse_WithInvalidBody_Returns400ValidationProblem_AndDoesNotPersist()
    {
        var teacher = await factory.WithDbAsync(db => db.UserAsync(UserRole.Teacher));
        var before = await factory.WithDbAsync(db => db.Courses.CountAsync());

        var response = await _client.PostAsJsonAsync("/api/courses", new { title = "", category = "", teacherId = teacher.Id });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Contains("Title", problem!.Errors.Keys);
        Assert.Contains("Category", problem.Errors.Keys);
        Assert.Equal(before, await factory.WithDbAsync(db => db.Courses.CountAsync()));
    }

    [Fact]
    public async Task CreateCourse_ByStudent_Returns422()
    {
        var student = await factory.WithDbAsync(db => db.UserAsync(UserRole.Student));

        var response = await _client.PostAsJsonAsync("/api/courses",
            new CreateCourseRequest("Not allowed", null, "x1", student.Id));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }

    [Fact]
    public async Task GetCourse_ReturnsNestedTeacherAndOrderedLessons()
    {
        var course = await factory.WithDbAsync(async db =>
        {
            var t = await db.UserAsync(UserRole.Teacher);
            return await db.CourseAsync(t.Id, lessons: 3);
        });

        var dto = await _client.GetFromJsonAsync<CourseDetailsDto>($"/api/courses/{course.Id}");

        Assert.Equal(3, dto!.Lessons.Count);
        Assert.Equal([1, 2, 3], dto.Lessons.Select(l => l.Order));
        Assert.Equal("Test Teacher", dto.Teacher.FullName);
    }

    [Fact]
    public async Task GetCourse_Unknown_Returns404Problem()
    {
        var response = await _client.GetAsync($"/api/courses/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal(404, problem!.Status);
        Assert.True(problem.Extensions.ContainsKey("traceId"));
    }

    [Fact]
    public async Task SearchCourses_FiltersByCategory_AndPaginates()
    {
        var category = $"cat{Guid.NewGuid():N}"[..12];
        await factory.WithDbAsync(async db =>
        {
            var t = await db.UserAsync(UserRole.Teacher);
            for (var i = 0; i < 5; i++)
            {
                await db.CourseAsync(t.Id, category: category);
            }
        });

        var page = await _client.GetFromJsonAsync<PagedResult<CourseListItemDto>>(
            $"/api/courses?category={category}&page=2&pageSize=2&sortBy=createdAt");

        Assert.Equal(5, page!.TotalCount);
        Assert.Equal(3, page.TotalPages);
        Assert.Equal(2, page.Items.Count);
        Assert.All(page.Items, c => Assert.Equal(2, c.LessonCount));
    }

    [Fact]
    public async Task SearchCourses_WithTooLargePageSize_Returns400()
    {
        var response = await _client.GetAsync("/api/courses?pageSize=1000");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task DeleteCourse_WithStudents_Returns409_AndKeepsCourse()
    {
        var (courseId, studentId) = await factory.WithDbAsync(async db =>
        {
            var t = await db.UserAsync(UserRole.Teacher);
            var s = await db.UserAsync(UserRole.Student);
            var c = await db.CourseAsync(t.Id);
            return (c.Id, s.Id);
        });
        (await _client.PostAsJsonAsync($"/api/courses/{courseId}/enrollments", new { studentId })).EnsureSuccessStatusCode();

        var response = await _client.DeleteAsync($"/api/courses/{courseId}");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.True(await factory.WithDbAsync(db => db.Courses.AnyAsync(c => c.Id == courseId)));
    }
}
