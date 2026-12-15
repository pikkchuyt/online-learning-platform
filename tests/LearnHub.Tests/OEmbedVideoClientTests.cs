using System.Net;
using System.Text;

using LearnHub.Domain.Exceptions;
using LearnHub.Infrastructure.External;

using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace LearnHub.Tests;

/// <summary>Клієнт зовнішнього API тестується без справжньої мережі — через підмінений HttpMessageHandler.</summary>
public sealed class OEmbedVideoClientTests
{
    private const string VideoUrl = "https://www.youtube.com/watch?v=GhQdlIFylQ8";

    [Fact]
    public async Task ParsesResponse_AndCachesIt()
    {
        var handler = new FakeHandler(_ => Json("""{"title":"C# course","author_name":"Author","thumbnail_url":"https://img/x.jpg"}"""));
        var client = Create(handler);

        var first = await client.GetAsync(VideoUrl);
        var second = await client.GetAsync(VideoUrl);

        Assert.Equal("C# course", first!.Title);
        Assert.Equal("YouTube", first.Provider);
        Assert.False(first.FromCache);
        Assert.True(second!.FromCache);
        Assert.Equal(1, handler.Calls); // другий виклик не пішов у мережу
    }

    [Fact]
    public async Task Returns_Null_WhenVideoNotFound()
    {
        var client = Create(new FakeHandler(_ => new HttpResponseMessage(HttpStatusCode.NotFound)));

        Assert.Null(await client.GetAsync(VideoUrl));
    }

    [Fact]
    public async Task Returns_Null_ForUnsupportedHost_WithoutNetworkCall()
    {
        var handler = new FakeHandler(_ => Json("{}"));
        var client = Create(handler);

        Assert.Null(await client.GetAsync("https://example.com/video.mp4"));
        Assert.Equal(0, handler.Calls);
    }

    [Fact]
    public async Task Throws_ExternalServiceException_OnServerError()
    {
        var client = Create(new FakeHandler(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError)));

        await Assert.ThrowsAsync<ExternalServiceException>(() => client.GetAsync(VideoUrl));
    }

    [Fact]
    public async Task Throws_ExternalServiceException_OnNetworkFailure()
    {
        var client = Create(new FakeHandler(_ => throw new HttpRequestException("connection refused")));

        var ex = await Assert.ThrowsAsync<ExternalServiceException>(() => client.GetAsync(VideoUrl));
        Assert.Contains("unavailable", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Throws_ExternalServiceException_OnTimeout()
    {
        var handler = new FakeHandler(_ => Json("{}"), delay: TimeSpan.FromSeconds(5));
        var http = new HttpClient(handler) { Timeout = TimeSpan.FromMilliseconds(200) };
        var client = new OEmbedVideoClient(http, new MemoryCache(new MemoryCacheOptions()), Options.Create(new VideoMetadataOptions()));

        var ex = await Assert.ThrowsAsync<ExternalServiceException>(() => client.GetAsync(VideoUrl));
        Assert.Contains("in time", ex.Message, StringComparison.Ordinal);
    }

    private static OEmbedVideoClient Create(HttpMessageHandler handler) =>
        new(new HttpClient(handler), new MemoryCache(new MemoryCacheOptions()), Options.Create(new VideoMetadataOptions()));

    private static HttpResponseMessage Json(string json) =>
        new(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    private sealed class FakeHandler(Func<HttpRequestMessage, HttpResponseMessage> respond, TimeSpan? delay = null) : HttpMessageHandler
    {
        public int Calls { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            if (delay is not null)
            {
                await Task.Delay(delay.Value, cancellationToken);
            }

            return respond(request);
        }
    }
}
