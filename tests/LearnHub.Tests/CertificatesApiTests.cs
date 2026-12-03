using System.Net;
using System.Net.Http.Json;

using LearnHub.Application.Enrollments;
using LearnHub.Application.Jobs;
using LearnHub.Domain.Enums;
using LearnHub.Tests.Infrastructure;

using Microsoft.EntityFrameworkCore;

namespace LearnHub.Tests;

[Collection(ApiCollection.Name)]
public sealed class CertificatesApiTests(LearnHubApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateClientAsAsync().GetAwaiter().GetResult();

    [Fact]
    public async Task RequestCertificate_Returns202Immediately_AndBackgroundWorkerCompletesJob()
    {
        var enrollmentId = await CompletedEnrollmentAsync();

        var response = await _client.PostAsync($"/api/enrollments/{enrollmentId}/certificate", null);

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        var job = await response.Content.ReadFromJsonAsync<JobDto>();
        Assert.Equal(new Uri($"/api/jobs/{job!.Id}", UriKind.Relative).ToString(), response.Headers.Location!.PathAndQuery);

        var finished = await WaitForJobAsync(job.Id);
        Assert.Equal("Succeeded", finished.Status);
        Assert.NotNull(finished.ResultUrl);

        var html = await _client.GetStringAsync(finished.ResultUrl);
        Assert.Contains("Сертифікат", html, StringComparison.Ordinal);
        Assert.True(await factory.WithDbAsync(db => db.Certificates.AnyAsync(c => c.EnrollmentId == enrollmentId)));
    }

    [Fact]
    public async Task RequestCertificate_ForUnfinishedCourse_Returns422_AndCreatesNoJob()
    {
        var enrollmentId = await factory.WithDbAsync(async db =>
        {
            var t = await db.UserAsync(UserRole.Teacher);
            var s = await db.UserAsync(UserRole.Student);
            var c = await db.CourseAsync(t.Id);
            var e = new Domain.Entities.Enrollment { Id = Guid.NewGuid(), CourseId = c.Id, StudentId = s.Id, EnrolledAt = DateTime.UtcNow };
            db.Enrollments.Add(e);
            await db.SaveChangesAsync();
            return e.Id;
        });

        var response = await _client.PostAsync($"/api/enrollments/{enrollmentId}/certificate", null);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.False(await factory.WithDbAsync(db => db.BackgroundJobs.AnyAsync(j => j.TargetId == enrollmentId)));
    }

    private async Task<JobDto> WaitForJobAsync(Guid jobId)
    {
        for (var i = 0; i < 50; i++)
        {
            var job = await _client.GetFromJsonAsync<JobDto>($"/api/jobs/{jobId}");
            if (job!.Status is "Succeeded" or "Failed")
            {
                return job;
            }

            await Task.Delay(100);
        }

        throw new TimeoutException("Background job did not finish in 5 seconds.");
    }

    private async Task<Guid> CompletedEnrollmentAsync()
    {
        var (courseId, studentId, lessonIds) = await factory.WithDbAsync(async db =>
        {
            var t = await db.UserAsync(UserRole.Teacher);
            var s = await db.UserAsync(UserRole.Student);
            var c = await db.CourseAsync(t.Id, lessons: 2);
            return (c.Id, s.Id, c.Lessons.Select(l => l.Id).ToList());
        });
        var enrollment = await (await _client.PostAsJsonAsync($"/api/courses/{courseId}/enrollments", new EnrollRequest(studentId)))
            .Content.ReadFromJsonAsync<EnrollmentDto>();
        foreach (var lessonId in lessonIds)
        {
            (await _client.PostAsJsonAsync($"/api/enrollments/{enrollment!.Id}/progress", new CompleteLessonRequest(lessonId)))
                .EnsureSuccessStatusCode();
        }

        return enrollment!.Id;
    }
}
