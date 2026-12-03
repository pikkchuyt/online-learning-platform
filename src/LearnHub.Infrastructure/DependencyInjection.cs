using LearnHub.Application.Auth;
using LearnHub.Application.Certificates;
using LearnHub.Application.Jobs;
using LearnHub.Application.Materials;
using LearnHub.Application.Videos;
using LearnHub.Domain.Interfaces;
using LearnHub.Infrastructure.Auth;
using LearnHub.Infrastructure.External;
using LearnHub.Infrastructure.Jobs;
using LearnHub.Infrastructure.Persistence;
using LearnHub.Infrastructure.Persistence.Repositories;
using LearnHub.Infrastructure.Storage;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Options;

using Polly;

namespace LearnHub.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration config)
    {
        // appsettings.json містить порожнє значення-заглушку, тому перевіряємо і null, і порожній рядок.
        var connectionString = config.GetConnectionString("Default");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "Connection string 'Default' is not configured. Set ConnectionStrings__Default env variable " +
                "or run: dotnet user-secrets set \"ConnectionStrings:Default\" \"<value>\" --project src/LearnHub.Api");
        }

        services.AddDbContext<AppDbContext>(o => o.UseNpgsql(connectionString));
        services.AddScoped<ICourseRepository, CourseRepository>();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<ILessonRepository, LessonRepository>();
        services.AddScoped<IEnrollmentRepository, EnrollmentRepository>();
        services.AddScoped<IQuizRepository, QuizRepository>();
        services.AddScoped<IMaterialRepository, MaterialRepository>();

        services.AddOptions<FileStorageOptions>()
            .Bind(config.GetSection(FileStorageOptions.SectionName))
            .Validate(o => o.MaxFileSizeMb is > 0 and <= 500, "FileStorage:MaxFileSizeMb must be between 1 and 500.")
            .Validate(o => !string.IsNullOrWhiteSpace(o.RootPath), "FileStorage:RootPath is required.")
            .ValidateOnStart();
        services.AddSingleton<IFileStorage, LocalFileStorage>();

        // Автентифікація: bcrypt + JWT. Ключ підпису — лише із секретів, перевіряється на старті.
        services.AddOptions<JwtOptions>()
            .Bind(config.GetSection(JwtOptions.SectionName))
            .Validate(o => System.Text.Encoding.UTF8.GetByteCount(o.SigningKey) >= 32, "Jwt:SigningKey must be at least 32 bytes (set it via user-secrets or Jwt__SigningKey).")
            .Validate(o => o.PreviousSigningKeys.All(k => System.Text.Encoding.UTF8.GetByteCount(k) >= 32), "Jwt:PreviousSigningKeys must be at least 32 bytes each.")
            .Validate(o => !o.PreviousSigningKeys.Contains(o.SigningKey), "Jwt:PreviousSigningKeys must not contain the current SigningKey.")
            .Validate(o => o.AccessTokenMinutes is > 0 and <= 60, "Jwt:AccessTokenMinutes must be 1..60.")
            .Validate(o => o.RefreshTokenDays is > 0 and <= 90, "Jwt:RefreshTokenDays must be 1..90.")
            .ValidateOnStart();
        services.AddSingleton<IPasswordHasher, BcryptPasswordHasher>();
        services.AddSingleton<IJwtTokenService, JwtTokenService>();
        services.AddScoped<ITokenRepository, TokenRepository>();

        // Фонові задачі: черга в пам'яті + BackgroundService, стан задач — у БД.
        services.AddScoped<IJobRepository, JobRepository>();
        services.AddScoped<ICertificateRepository, CertificateRepository>();
        services.AddSingleton<IJobQueue, ChannelJobQueue>();
        services.AddHostedService<JobWorker>();
        services.AddHostedService<TokenCleanupWorker>();
        services.AddOptions<CertificateOptions>()
            .Bind(config.GetSection(CertificateOptions.SectionName))
            .Validate(o => o.RenderDelaySeconds is >= 0 and <= 60, "Certificates:RenderDelaySeconds must be 0..60.")
            .ValidateOnStart();

        // Зовнішній REST API (oEmbed) з тайм-аутами, повторами та кешем.
        services.AddMemoryCache();
        services.AddOptions<VideoMetadataOptions>()
            .Bind(config.GetSection(VideoMetadataOptions.SectionName))
            .Validate(o => Uri.IsWellFormedUriString(o.YouTubeOEmbedUrl, UriKind.Absolute), "VideoMetadata:YouTubeOEmbedUrl is invalid.")
            .Validate(o => o.AttemptTimeoutSeconds > 0 && o.TotalTimeoutSeconds > o.AttemptTimeoutSeconds, "VideoMetadata timeouts are invalid.")
            .ValidateOnStart();
        services.AddHttpClient<IVideoMetadataClient, OEmbedVideoClient>(c =>
            {
                c.DefaultRequestHeaders.UserAgent.ParseAdd("LearnHub/1.0");
                c.Timeout = Timeout.InfiniteTimeSpan; // тайм-аути керуються resilience-pipeline нижче
            })
            .AddResilienceHandler("video-metadata", (pipeline, context) =>
            {
                var o = context.ServiceProvider.GetRequiredService<IOptions<VideoMetadataOptions>>().Value;
                pipeline.AddTimeout(TimeSpan.FromSeconds(o.TotalTimeoutSeconds));
                pipeline.AddRetry(new HttpRetryStrategyOptions
                {
                    MaxRetryAttempts = 2,
                    Delay = TimeSpan.FromMilliseconds(300),
                    BackoffType = DelayBackoffType.Exponential,
                    UseJitter = true,
                });
                pipeline.AddTimeout(TimeSpan.FromSeconds(o.AttemptTimeoutSeconds));
            });
        return services;
    }
}
