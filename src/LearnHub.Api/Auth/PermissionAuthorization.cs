using LearnHub.Application.Security;
using LearnHub.Domain.Enums;

using Microsoft.AspNetCore.Authorization;

namespace LearnHub.Api.Auth;

/// <summary>Вимога: роль користувача має містити вказаний дозвіл.</summary>
public sealed record PermissionRequirement(string Permission) : IAuthorizationRequirement;

public sealed class PermissionHandler : AuthorizationHandler<PermissionRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, PermissionRequirement requirement)
    {
        var roleClaim = context.User.FindFirst("role")?.Value;
        if (Enum.TryParse<UserRole>(roleClaim, out var role) && Permissions.ForRole(role).Contains(requirement.Permission))
        {
            context.Succeed(requirement);
        }

        // Інакше — вимога не виконана: автентифікований користувач отримає 403, анонімний — 401.
        return Task.CompletedTask;
    }
}
