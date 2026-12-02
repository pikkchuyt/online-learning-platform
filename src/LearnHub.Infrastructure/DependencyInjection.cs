using LearnHub.Application.Materials;
using LearnHub.Domain.Interfaces;
using LearnHub.Infrastructure.Persistence;
using LearnHub.Infrastructure.Persistence.Repositories;
using LearnHub.Infrastructure.Storage;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LearnHub.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration config)
    {
        var connectionString = config.GetConnectionString("Default")
            ?? throw new InvalidOperationException("Connection string 'Default' is not configured.");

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
        return services;
    }
}
