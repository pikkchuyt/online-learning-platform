using System.Reflection;

using Microsoft.OpenApi;

namespace LearnHub.Api.Extensions;

public static class SwaggerExtensions
{
    public static IServiceCollection AddSwaggerDocumentation(this IServiceCollection services)
    {
        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen(options =>
        {
            options.SwaggerDoc("v1", new OpenApiInfo
            {
                Title = "LearnHub API",
                Version = "v1",
                Description = "Платформа онлайн-навчання: курси, уроки, матеріали, записи студентів, прогрес і тести.",
            });

            // Кнопка Authorize у Swagger UI: Bearer JWT для захищених endpoint-ів.
            options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                Description = "Access token з POST /api/auth/login (без префікса Bearer).",
            });
            options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference("Bearer", document)] = [],
            });

            // XML-коментарі з контролерів (Api) і DTO (Application) потрапляють в опис специфікації.
            foreach (var assembly in new[] { Assembly.GetExecutingAssembly(), typeof(LearnHub.Application.DependencyInjection).Assembly })
            {
                var xml = Path.Combine(AppContext.BaseDirectory, $"{assembly.GetName().Name}.xml");
                if (File.Exists(xml))
                {
                    options.IncludeXmlComments(xml, includeControllerXmlComments: true);
                }
            }
        });
        return services;
    }
}
