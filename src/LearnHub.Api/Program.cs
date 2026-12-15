using LearnHub.Api.Auth;
using LearnHub.Api.Extensions;
using LearnHub.Api.Middleware;
using LearnHub.Application;
using LearnHub.Infrastructure;
using LearnHub.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers()
    .AddJsonOptions(o =>
    {
        // Mass assignment: невідомі поля в JSON (role, teacherId, studentId, id, …) — це 400, а не тихе ігнорування.
        o.JsonSerializerOptions.UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow;
        o.JsonSerializerOptions.MaxDepth = 32;

        // Помилки розбору JSON без внутрішніх деталей (типи .NET, повідомлення серіалізатора).
        o.AllowInputFormatterExceptionMessages = false;
    });
builder.Services.AddProblemDetails();
builder.Services.AddSwaggerDocumentation();
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddJwtAuthentication();
builder.Services.AddExternalAuthentication(builder.Configuration);
builder.Services.AddSingleton<ExternalLoginCodes>();
builder.Services.AddApiSecurity(builder.Configuration);
builder.Services.AddSingleton(builder.Configuration.GetSection(RequestLimitsSettings.SectionName).Get<RequestLimitsSettings>() ?? new RequestLimitsSettings());
builder.Services.AddHealthChecks().AddDbContextCheck<AppDbContext>("database");

var app = builder.Build();

if (!app.Environment.IsProduction())
{
    app.UseSwagger();
    app.UseSwaggerUI(o =>
    {
        o.SwaggerEndpoint("/swagger/v1/swagger.json", "LearnHub API v1");
        o.EnablePersistAuthorization();
    });
}

if (app.Environment.IsDevelopment())
{
    // Локально: застосувати міграції та заповнити демо-дані.
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.MigrateAsync();
    await DbSeeder.SeedAsync(db);
}

app.UseForwardedHeaders();
app.UseMiddleware<ExceptionHandlingMiddleware>();
app.UseStatusCodePages();
if (app.Environment.IsProduction())
{
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseSecurityHeaders();
app.UseRouting();
app.UseMiddleware<RequestBodyLimitMiddleware>();
app.UseCors(CorsSettings.PolicyName);
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

await app.RunAsync();

/// <summary>Потрібен для WebApplicationFactory в інтеграційних тестах.</summary>
public partial class Program;
