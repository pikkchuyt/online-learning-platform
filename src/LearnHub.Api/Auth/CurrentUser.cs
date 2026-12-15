using System.IdentityModel.Tokens.Jwt;

using LearnHub.Application.Security;
using LearnHub.Domain.Enums;

namespace LearnHub.Api.Auth;

/// <summary>Поточний користувач із перевіреного JWT (claims sub і role).</summary>
public sealed class CurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    private System.Security.Claims.ClaimsPrincipal? Principal => accessor.HttpContext?.User;

    public bool IsAuthenticated => Principal?.Identity?.IsAuthenticated == true;

    public Guid Id =>
        IsAuthenticated && Guid.TryParse(Principal!.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, out var id) ? id : Guid.Empty;

    public UserRole? Role =>
        IsAuthenticated && Enum.TryParse<UserRole>(Principal!.FindFirst("role")?.Value, out var role) ? role : null;
}
