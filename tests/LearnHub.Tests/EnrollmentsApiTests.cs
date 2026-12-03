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
    [Fact]
    public async Task Enroll_Twice_Returns409_AndKeepsSingleRow()
    {
        var courseId = await SeedCourseAsync(published: true);
        var (student, client) = await factory.CreateUserClientAsync(UserRole.Student);

        var first = await client.PostAsync($"/api/courses/{courseId}/enrollments", null);
        var second = await client.PostAsync($"/api/courses/{courseId}/enrollments", null);

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        Assert.Equal(1, await factory.WithDbAsync(db =>
            db.Enrollments.CountAsync(e => e.CourseId == courseId && e.StudentId == student.Id)));
    }

    [Fact]
    public async Task Enroll_InDraftCourse_Returns404()
    {
        var courseId = await SeedCourseAsync(published: false);
        var client = await factory.CreateClientAsAsync(UserRole.Student);

        var response = await client.PostAsync($"/api/courses/{courseId}/enrollments", null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Enroll_AsTeacher_Returns403()
    {
        var courseId = await SeedCourseAsync(published: true);
        var client = await factory.CreateClientAsAsync(UserRole.Teacher);

        var response = await client.PostAsync($"/api/courses/{courseId}/enrollments", null);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task CompletingAllLessons_MarksEnrollmentCompleted()
    {
        var courseId = await SeedCourseAsync(published: true);
        var client = await factory.CreateClientAsAsync(UserRole.Student);
        var enrollment = await (await client.PostAsync($"/api/courses/{courseId}/enrollments", null))
            .Content.ReadFromJsonAsync<EnrollmentDto>();
        var lessonIds = await factory.WithDbAsync(db =>
            db.Lessons.Where(l => l.CourseId == courseId).OrderBy(l => l.Order).Select(l => l.Id).ToListAsync());

        EnrollmentProgressDto? progress = null;
        foreach (var lessonId in lessonIds)
        {
            var r = await client.PostAsJsonAsync($"/api/enrollments/{enrollment!.Id}/progress", new CompleteLessonRequest(lessonId));
            Assert.Equal(HttpStatusCode.OK, r.StatusCode);
            progress = await r.Content.ReadFromJsonAsync<EnrollmentProgressDto>();
        }

        Assert.Equal(100, progress!.PercentComplete);
        Assert.Equal("Completed", progress.Status);
        var status = await factory.WithDbAsync(db => db.Enrollments.Where(e => e.Id == enrollment!.Id).Select(e => e.Status).SingleAsync());
        Assert.Equal(EnrollmentStatus.Completed, status);
    }

    [Fact]
    public async Task Progress_IsVisibleToOwnerAndCourseTeacher_ButNotToOtherStudent()
    {
        var (teacher, teacherClient) = await factory.CreateUserClientAsync(UserRole.Teacher);
        var courseId = await factory.WithDbAsync(async db => (await db.CourseAsync(teacher.Id)).Id);
        var owner = await factory.CreateClientAsAsync(UserRole.Student);
        var stranger = await factory.CreateClientAsAsync(UserRole.Student);
        var enrollment = await (await owner.PostAsync($"/api/courses/{courseId}/enrollments", null))
            .Content.ReadFromJsonAsync<EnrollmentDto>();
        var lessonId = await factory.WithDbAsync(db => db.Lessons.Where(l => l.CourseId == courseId).Select(l => l.Id).FirstAsync());

        Assert.Equal(HttpStatusCode.OK, (await owner.GetAsync($"/api/enrollments/{enrollment!.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await teacherClient.GetAsync($"/api/enrollments/{enrollment.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await stranger.GetAsync($"/api/enrollments/{enrollment.Id}")).StatusCode);

        // чужий студент не може «пройти урок» за іншого
        var hijack = await stranger.PostAsJsonAsync($"/api/enrollments/{enrollment.Id}/progress", new CompleteLessonRequest(lessonId));
        Assert.Equal(HttpStatusCode.Forbidden, hijack.StatusCode);
        Assert.False(await factory.WithDbAsync(db => db.LessonProgress.AnyAsync(p => p.EnrollmentId == enrollment.Id)));
    }

    [Fact]
    public async Task CourseStudentsList_OnlyForCourseTeacher()
    {
        var (teacher, owner) = await factory.CreateUserClientAsync(UserRole.Teacher);
        var courseId = await factory.WithDbAsync(async db => (await db.CourseAsync(teacher.Id)).Id);
        var otherTeacher = await factory.CreateClientAsAsync(UserRole.Teacher);

        Assert.Equal(HttpStatusCode.OK, (await owner.GetAsync($"/api/courses/{courseId}/enrollments")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await otherTeacher.GetAsync($"/api/courses/{courseId}/enrollments")).StatusCode);
    }

    private Task<Guid> SeedCourseAsync(bool published) =>
        factory.WithDbAsync(async db =>
        {
            var t = await db.UserAsync(UserRole.Teacher);
            return (await db.CourseAsync(t.Id, lessons: 2, published: published)).Id;
        });
}
