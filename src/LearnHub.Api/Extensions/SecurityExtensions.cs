using System.Globalization;
using System.Threading.RateLimiting;

using Microsoft.AspNetCore.HttpOverrides;

namespace LearnHub.Api.Extensions;

public sealed class CorsSettings
{
    public const string SectionName = "Cors";
    public const string PolicyName = "Frontend";

    /// <summary>Точні origin-и клієнтів (схема + хост + порт). Без "*".</summary>
    public string[] AllowedOrigins { get; set; } = [];
}

public static class SecurityExtensions
{
    public const string AuthRateLimitPolicy = "auth";

    public static IServiceCollection AddApiSecurity(this IServiceCollection services, IConfiguration config)
    {
        // CORS: дозволяємо лише відомі фронтенди; credentials не потрібні, бо токен передається
        // в заголовку Authorization, а не в cookie.
        var cors = config.GetSection(CorsSettings.SectionName).Get<CorsSettings>() ?? new CorsSettings();
        services.Configure<CorsSettings>(config.GetSection(CorsSettings.SectionName));
        services.AddCors(o => o.AddPolicy(CorsSettings.PolicyName, p => p
            .WithOrigins(cors.AllowedOrigins)
            .WithMethods("GET", "POST", "PUT", "DELETE")
            .WithHeaders("Authorization", "Content-Type")
            .WithExposedHeaders("Location")
            .SetPreflightMaxAge(TimeSpan.FromMinutes(10))));

        // Захист від перебору паролів: N спроб входу / оновлення за хвилину з однієї IP (типово 10).
        var authPermitLimit = config.GetValue("RateLimiting:AuthPermitPerMinute", 10);
        services.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            o.OnRejected = async (ctx, ct) =>
            {
                var response = ctx.HttpContext.Response;
                if (ctx.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                {
                    response.Headers.RetryAfter = ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
                }

                await Results.Problem(
                    statusCode: StatusCodes.Status429TooManyRequests,
                    title: "Too Many Requests",
                    type: "https://www.rfc-editor.org/rfc/rfc6585#section-4",
                    detail: "Забагато спроб. Повторіть пізніше.")
                    .ExecuteAsync(ctx.HttpContext);
            };
            o.AddPolicy(AuthRateLimitPolicy, ctx => RateLimitPartition.GetFixedWindowLimiter(
                ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = authPermitLimit,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0,
                }));
        });

        // HTTPS за reverse proxy (nginx / ingress): довіряємо X-Forwarded-Proto/For,
        // щоб UseHttpsRedirection і HSTS бачили справжню схему.
        services.Configure<ForwardedHeadersOptions>(o =>
        {
            o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        });

        services.AddHsts(o =>
        {
            o.MaxAge = TimeSpan.FromDays(365);
            o.IncludeSubDomains = true;
        });

        return services;
    }

    /// <summary>Заголовки безпеки для кожної відповіді API.</summary>
    public static IApplicationBuilder UseSecurityHeaders(this IApplicationBuilder app) =>
        app.Use(async (context, next) =>
        {
            context.Response.OnStarting(() =>
            {
                var h = context.Response.Headers;
                h["X-Content-Type-Options"] = "nosniff";
                h["X-Frame-Options"] = "DENY";
                h["Referrer-Policy"] = "no-referrer";
                h["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
                h["Cross-Origin-Opener-Policy"] = "same-origin";

                // API повертає JSON/файли — забороняємо будь-які активні ресурси.
                // Swagger UI потребує власних скриптів і стилів, тому для нього політика м'якша.
                h.ContentSecurityPolicy = context.Request.Path.StartsWithSegments("/swagger")
                    ? "default-src 'self'; script-src 'self' 'unsafe-inline'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; frame-ancestors 'none'"
                    : "default-src 'none'; frame-ancestors 'none'; sandbox";
                return Task.CompletedTask;
            });
            await next();
        });
}
