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
    private readonly HttpClient _anonymous = factory.CreateClient();

    [Fact]
    public async Task CreateCourse_AsTeacher_Returns201_OwnerTakenFromToken()
    {
        var (teacher, client) = await factory.CreateUserClientAsync(UserRole.Teacher);

        var response = await client.PostAsJsonAsync("/api/courses",
            new CreateCourseRequest("Integration testing 101", "xUnit + WebApplicationFactory", "Testing"));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var dto = await response.Content.ReadFromJsonAsync<CourseDetailsDto>();
        Assert.NotNull(response.Headers.Location);
        Assert.Equal(teacher.Id, dto!.Teacher.Id);

        var saved = await factory.WithDbAsync(db => db.Courses.AsNoTracking().SingleAsync(c => c.Id == dto.Id));
        Assert.Equal("testing", saved.Category);
        Assert.Equal(teacher.Id, saved.TeacherId);
        Assert.False(saved.IsPublished);
    }

    [Fact]
    public async Task CreateCourse_WithInvalidBody_Returns400ValidationProblem_AndDoesNotPersist()
    {
        var client = await factory.CreateClientAsAsync(UserRole.Teacher);
        var before = await factory.WithDbAsync(db => db.Courses.CountAsync());

        var response = await client.PostAsJsonAsync("/api/courses", new { title = "", category = "" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Contains("Title", problem!.Errors.Keys);
        Assert.Contains("Category", problem.Errors.Keys);
        Assert.Equal(before, await factory.WithDbAsync(db => db.Courses.CountAsync()));
    }

    [Fact]
    public async Task CreateCourse_Anonymous_Returns401_Student_Returns403()
    {
        var student = await factory.CreateClientAsAsync(UserRole.Student);
        var body = new CreateCourseRequest("Not allowed", null, "x1");

        var anonymous = await _anonymous.PostAsJsonAsync("/api/courses", body);
        var forbidden = await student.PostAsJsonAsync("/api/courses", body);

        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
    }

    [Fact]
    public async Task GetCourse_ReturnsNestedTeacherAndOrderedLessons()
    {
        var course = await factory.WithDbAsync(async db =>
        {
            var t = await db.UserAsync(UserRole.Teacher);
            return await db.CourseAsync(t.Id, lessons: 3);
        });

        var dto = await _anonymous.GetFromJsonAsync<CourseDetailsDto>($"/api/courses/{course.Id}");

        Assert.Equal(3, dto!.Lessons.Count);
        Assert.Equal([1, 2, 3], dto.Lessons.Select(l => l.Order));
        Assert.Equal("Test Teacher", dto.Teacher.FullName);
    }

    [Fact]
    public async Task DraftCourse_IsHiddenFromOthers_ButVisibleToOwner()
    {
        var (teacher, owner) = await factory.CreateUserClientAsync(UserRole.Teacher);
        var draft = await factory.WithDbAsync(db => db.CourseAsync(teacher.Id, published: false));
        var otherTeacher = await factory.CreateClientAsAsync(UserRole.Teacher);

        Assert.Equal(HttpStatusCode.NotFound, (await _anonymous.GetAsync($"/api/courses/{draft.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await otherTeacher.GetAsync($"/api/courses/{draft.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await owner.GetAsync($"/api/courses/{draft.Id}")).StatusCode);
    }

    [Fact]
    public async Task UpdateCourse_ByAnotherTeacher_Returns403_ByAdmin_Returns200()
    {
        var course = await factory.WithDbAsync(async db => await db.CourseAsync((await db.UserAsync(UserRole.Teacher)).Id));
        var otherTeacher = await factory.CreateClientAsAsync(UserRole.Teacher);
        var admin = await factory.CreateClientAsAsync(UserRole.Admin);
        var body = new UpdateCourseRequest("Renamed course", "d", "testing", true);

        var forbidden = await otherTeacher.PutAsJsonAsync($"/api/courses/{course.Id}", body);
        var allowed = await admin.PutAsJsonAsync($"/api/courses/{course.Id}", body);

        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
        Assert.Equal("Renamed course", await factory.WithDbAsync(db => db.Courses.Where(c => c.Id == course.Id).Select(c => c.Title).SingleAsync()));
    }

    [Fact]
    public async Task GetCourse_Unknown_Returns404Problem()
    {
        var response = await _anonymous.GetAsync($"/api/courses/{Guid.NewGuid()}");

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

            await db.CourseAsync(t.Id, category: category, published: false); // чернетка не видна анонімам
        });

        var page = await _anonymous.GetFromJsonAsync<PagedResult<CourseListItemDto>>(
            $"/api/courses?category={category}&page=2&pageSize=2&sortBy=createdAt");

        Assert.Equal(5, page!.TotalCount);
        Assert.Equal(3, page.TotalPages);
        Assert.Equal(2, page.Items.Count);
        Assert.All(page.Items, c => Assert.Equal(2, c.LessonCount));
    }

    [Fact]
    public async Task SearchCourses_WithTooLargePageSize_Returns400()
    {
        var response = await _anonymous.GetAsync("/api/courses?pageSize=1000");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task DeleteCourse_WithStudents_Returns409_AndKeepsCourse()
    {
        var (teacher, owner) = await factory.CreateUserClientAsync(UserRole.Teacher);
        var course = await factory.WithDbAsync(db => db.CourseAsync(teacher.Id));
        var student = await factory.CreateClientAsAsync(UserRole.Student);
        (await student.PostAsync($"/api/courses/{course.Id}/enrollments", null)).EnsureSuccessStatusCode();

        var response = await owner.DeleteAsync($"/api/courses/{course.Id}");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.True(await factory.WithDbAsync(db => db.Courses.AnyAsync(c => c.Id == course.Id)));
    }
}
