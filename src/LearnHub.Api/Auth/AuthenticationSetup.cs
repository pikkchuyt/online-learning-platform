using System.IdentityModel.Tokens.Jwt;

using LearnHub.Application.Security;
using LearnHub.Domain.Interfaces;
using LearnHub.Infrastructure.Auth;

using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace LearnHub.Api.Auth;

public static class AuthenticationSetup
{
    public static IServiceCollection AddJwtAuthentication(this IServiceCollection services)
    {
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();

        // Параметри перевірки беруться з тих самих JwtOptions, що й видача токена.
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((bearer, jwt) =>
            {
                var o = jwt.Value;
                bearer.MapInboundClaims = false; // залишити sub / role / email без перейменування
                bearer.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = o.Issuer,
                    ValidateAudience = true,
                    ValidAudience = o.Audience,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKeys = [JwtTokenService.CreateKey(o.SigningKey), .. o.PreviousSigningKeys.Select(JwtTokenService.CreateKey)],
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256], // "alg":"none" та інші — відхиляються
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.FromSeconds(30),
                    NameClaimType = JwtRegisteredClaimNames.Sub,
                    RoleClaimType = "role",
                };
                bearer.Events = new JwtBearerEvents
                {
                    // Після перевірки підпису — перевіряємо, чи токен не відкликано (logout).
                    OnTokenValidated = async context =>
                    {
                        var jti = context.Principal?.FindFirst(JwtRegisteredClaimNames.Jti)?.Value;
                        var tokens = context.HttpContext.RequestServices.GetRequiredService<ITokenRepository>();
                        if (string.IsNullOrEmpty(jti) || await tokens.IsAccessRevokedAsync(jti, context.HttpContext.RequestAborted))
                        {
                            context.Fail("Token has been revoked.");
                        }
                    },
                };
            });

        // За замовчуванням усе вимагає автентифікації; публічні endpoint-и позначені [AllowAnonymous].
        var authorization = services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

        // RBAC: одна policy на кожен дозвіл; роль → дозволи визначає Permissions.ForRole.
        foreach (var permission in Permissions.All)
        {
            authorization.AddPolicy(permission, p => p.RequireAuthenticatedUser().AddRequirements(new PermissionRequirement(permission)));
        }

        services.AddSingleton<IAuthorizationHandler, PermissionHandler>();
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUser, CurrentUser>();

        return services;
    }
}
