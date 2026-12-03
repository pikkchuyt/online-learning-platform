using LearnHub.Application.Auth;
using LearnHub.Application.Certificates;
using LearnHub.Application.Courses;
using LearnHub.Application.Enrollments;
using LearnHub.Application.Lessons;
using LearnHub.Application.Materials;
using LearnHub.Application.Quizzes;
using LearnHub.Application.Users;
using LearnHub.Application.Videos;

using Microsoft.Extensions.DependencyInjection;

namespace LearnHub.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<ICourseService, CourseService>();
        services.AddScoped<ILessonService, LessonService>();
        services.AddScoped<IEnrollmentService, EnrollmentService>();
        services.AddScoped<IQuizService, QuizService>();
        services.AddScoped<IMaterialService, MaterialService>();
        services.AddScoped<ICertificateService, CertificateService>();
        services.AddScoped<IVideoInfoService, VideoInfoService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IUserAdminService, UserAdminService>();
        return services;
    }
}
