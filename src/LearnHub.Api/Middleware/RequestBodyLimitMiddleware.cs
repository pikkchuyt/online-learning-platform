using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Http.Metadata;

namespace LearnHub.Api.Middleware;

public sealed class RequestLimitsSettings
{
    public const string SectionName = "RequestLimits";

    /// <summary>Ліміт тіла звичайного запиту (JSON), КБ. Endpoint-и з [RequestSizeLimit] мають власний ліміт.</summary>
    public int MaxBodyKb { get; set; } = 256;
}

/// <summary>
/// Обмеження розміру тіла запиту: типово 256 КБ (JSON), для завантаження файлів — ліміт з [RequestSizeLimit].
/// Якщо Content-Length більший за ліміт — 413 одразу, без читання тіла;
/// для chunked-запитів ліміт передається серверу (Kestrel обриває читання на межі).
/// </summary>
public sealed class RequestBodyLimitMiddleware(RequestDelegate next, RequestLimitsSettings settings)
{
    public Task InvokeAsync(HttpContext context)
    {
        var endpointLimit = context.GetEndpoint()?.Metadata.GetMetadata<IRequestSizeLimitMetadata>();
        var limit = endpointLimit is not null ? endpointLimit.MaxRequestBodySize : settings.MaxBodyKb * 1024L;

        if (limit is { } max)
        {
            if (context.Request.ContentLength > max)
            {
                throw new BadHttpRequestException($"Request body is larger than the limit of {max} bytes.", StatusCodes.Status413PayloadTooLarge);
            }

            var feature = context.Features.Get<IHttpMaxRequestBodySizeFeature>();
            if (feature is { IsReadOnly: false })
            {
                feature.MaxRequestBodySize = max;
            }
        }

        return next(context);
    }
}
