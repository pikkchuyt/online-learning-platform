using System.Net;
using System.Net.Http.Json;

using LearnHub.Application.Enrollments;
using LearnHub.Domain.Enums;
using LearnHub.Tests.Infrastructure;

using Microsoft.EntityFrameworkCore;

namespace LearnHub.Tests;

[Collection(ApiCollection.Name)]
public sealed class EnrollmentsApiTests(LearnHubApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateClientAsAsync().GetAwaiter().GetResult();

    [Fact]
    public async Task Enroll_Twice_Returns409_AndKeepsSingleRow()
    {
        var (courseId, studentId) = await SeedAsync(published: true);

        var first = await _client.PostAsJsonAsync($"/api/courses/{courseId}/enrollments", new EnrollRequest(studentId));
        var second = await _client.PostAsJsonAsync($"/api/courses/{courseId}/enrollments", new EnrollRequest(studentId));

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        Assert.Equal(1, await factory.WithDbAsync(db =>
            db.Enrollments.CountAsync(e => e.CourseId == courseId && e.StudentId == studentId)));
    }

    [Fact]
    public async Task Enroll_InUnpublishedCourse_Returns422()
    {
        var (courseId, studentId) = await SeedAsync(published: false);

        var response = await _client.PostAsJsonAsync($"/api/courses/{courseId}/enrollments", new EnrollRequest(studentId));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }

    [Fact]
    public async Task CompletingAllLessons_MarksEnrollmentCompleted()
    {
        var (courseId, studentId) = await SeedAsync(published: true);
        var enrollment = await (await _client.PostAsJsonAsync($"/api/courses/{courseId}/enrollments", new EnrollRequest(studentId)))
            .Content.ReadFromJsonAsync<EnrollmentDto>();
        var lessonIds = await factory.WithDbAsync(db =>
            db.Lessons.Where(l => l.CourseId == courseId).OrderBy(l => l.Order).Select(l => l.Id).ToListAsync());

        EnrollmentProgressDto? progress = null;
        foreach (var lessonId in lessonIds)
        {
            var r = await _client.PostAsJsonAsync($"/api/enrollments/{enrollment!.Id}/progress", new CompleteLessonRequest(lessonId));
            Assert.Equal(HttpStatusCode.OK, r.StatusCode);
            progress = await r.Content.ReadFromJsonAsync<EnrollmentProgressDto>();
        }

        Assert.Equal(100, progress!.PercentComplete);
        Assert.Equal("Completed", progress.Status);
        var status = await factory.WithDbAsync(db => db.Enrollments.Where(e => e.Id == enrollment!.Id).Select(e => e.Status).SingleAsync());
        Assert.Equal(EnrollmentStatus.Completed, status);
        Assert.Equal(lessonIds.Count, await factory.WithDbAsync(db => db.LessonProgress.CountAsync(p => p.EnrollmentId == enrollment!.Id)));
    }

    private Task<(Guid CourseId, Guid StudentId)> SeedAsync(bool published) =>
        factory.WithDbAsync(async db =>
        {
            var t = await db.UserAsync(UserRole.Teacher);
            var s = await db.UserAsync(UserRole.Student);
            var c = await db.CourseAsync(t.Id, lessons: 2, published: published);
            return (c.Id, s.Id);
        });
}
