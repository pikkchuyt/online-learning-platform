using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

using LearnHub.Application.Materials;
using LearnHub.Domain.Enums;
using LearnHub.Tests.Infrastructure;

using Microsoft.EntityFrameworkCore;

namespace LearnHub.Tests;

[Collection(ApiCollection.Name)]
public sealed class MaterialsApiTests(LearnHubApiFactory factory)
{
    private static readonly byte[] PdfBytes = [.. "%PDF-1.4\n% test material\n%%EOF"u8];
    private HttpClient _client = null!; // викладач — власник курсу, створюється в SeedLessonAsync

    [Fact]
    public async Task UploadPdf_Returns201_StoresFile_AndDownloadReturnsSameBytes()
    {
        var lessonId = await SeedLessonAsync();

        var response = await _client.PostAsync($"/api/lessons/{lessonId}/materials", Form("notes.pdf", PdfBytes, "application/pdf"));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var dto = await response.Content.ReadFromJsonAsync<MaterialDto>();
        Assert.Equal("application/pdf", dto!.ContentType);

        var row = await factory.WithDbAsync(db => db.LessonMaterials.AsNoTracking().SingleAsync(m => m.Id == dto.Id));
        Assert.True(File.Exists(Path.Combine(factory.StorageRoot, row.StoredFileName)));
        Assert.NotEqual("notes.pdf", row.StoredFileName);

        var download = await _client.GetAsync(dto.DownloadUrl);
        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        Assert.Equal("application/pdf", download.Content.Headers.ContentType?.MediaType);
        Assert.Equal(PdfBytes, await download.Content.ReadAsByteArrayAsync());
    }

    [Fact]
    public async Task Upload_ExeRenamedToPdf_Returns415_AndStoresNothing()
    {
        var lessonId = await SeedLessonAsync();

        var response = await _client.PostAsync($"/api/lessons/{lessonId}/materials",
            Form("homework.pdf", [0x4D, 0x5A, 0x90, 0x00, 0x03], "application/pdf"));

        Assert.Equal(HttpStatusCode.UnsupportedMediaType, response.StatusCode);
        Assert.False(await factory.WithDbAsync(db => db.LessonMaterials.AnyAsync(m => m.LessonId == lessonId)));
    }

    [Fact]
    public async Task Upload_FileOverLimit_Returns413()
    {
        var lessonId = await SeedLessonAsync();
        var big = new byte[(1024 * 1024) + 10]; // ліміт у тестах — 1 МБ
        PdfBytes.CopyTo(big, 0);

        var response = await _client.PostAsync($"/api/lessons/{lessonId}/materials", Form("big.pdf", big, "application/pdf"));

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
    }

    [Fact]
    public async Task Upload_EmptyFile_Returns422()
    {
        var lessonId = await SeedLessonAsync();

        var response = await _client.PostAsync($"/api/lessons/{lessonId}/materials", Form("empty.pdf", [], "application/pdf"));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }

    [Fact]
    public async Task DeleteMaterial_RemovesRowAndFile()
    {
        var lessonId = await SeedLessonAsync();
        var dto = await (await _client.PostAsync($"/api/lessons/{lessonId}/materials", Form("a.pdf", PdfBytes, "application/pdf")))
            .Content.ReadFromJsonAsync<MaterialDto>();
        var stored = await factory.WithDbAsync(db => db.LessonMaterials.Where(m => m.Id == dto!.Id).Select(m => m.StoredFileName).SingleAsync());

        var response = await _client.DeleteAsync($"/api/materials/{dto!.Id}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.False(File.Exists(Path.Combine(factory.StorageRoot, stored)));
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync(dto.DownloadUrl)).StatusCode);
    }

    private static MultipartFormDataContent Form(string fileName, byte[] bytes, string contentType)
    {
        var file = new ByteArrayContent(bytes);
        file.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        return new MultipartFormDataContent { { file, "file", fileName } };
    }

    [Fact]
    public async Task Download_AllowedForEnrolledStudent_ForbiddenForOthers()
    {
        var lessonId = await SeedLessonAsync();
        var dto = await (await _client.PostAsync($"/api/lessons/{lessonId}/materials", Form("lecture.pdf", PdfBytes, "application/pdf")))
            .Content.ReadFromJsonAsync<MaterialDto>();
        var courseId = await factory.WithDbAsync(db => db.Lessons.Where(l => l.Id == lessonId).Select(l => l.CourseId).SingleAsync());
        var enrolled = await factory.CreateClientAsAsync(UserRole.Student);
        (await enrolled.PostAsync($"/api/courses/{courseId}/enrollments", null)).EnsureSuccessStatusCode();
        var notEnrolled = await factory.CreateClientAsAsync(UserRole.Student);

        Assert.Equal(HttpStatusCode.OK, (await enrolled.GetAsync(dto!.DownloadUrl)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await notEnrolled.GetAsync(dto.DownloadUrl)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync(dto.DownloadUrl)).StatusCode);
    }

    [Fact]
    public async Task Upload_ByStudent_Returns403()
    {
        var lessonId = await SeedLessonAsync();
        var student = await factory.CreateClientAsAsync(UserRole.Student);

        var response = await student.PostAsync($"/api/lessons/{lessonId}/materials", Form("x.pdf", PdfBytes, "application/pdf"));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    private async Task<Guid> SeedLessonAsync()
    {
        var (teacher, client) = await factory.CreateUserClientAsync(UserRole.Teacher);
        _client = client;
        return await factory.WithDbAsync(async db => (await db.CourseAsync(teacher.Id, lessons: 1)).Lessons.Single().Id);
    }
}
