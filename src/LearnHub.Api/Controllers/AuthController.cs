using LearnHub.Api.Auth;
using LearnHub.Application.Auth;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace LearnHub.Api.Controllers;

/// <summary>Реєстрація, вхід, оновлення токена, вихід.</summary>
[ApiController]
[Route("api/auth")]
[Tags("Auth")]
[EnableRateLimiting(Extensions.SecurityExtensions.AuthRateLimitPolicy)]
public sealed class AuthController(IAuthService auth) : ControllerBase
{
    /// <summary>Реєстрація нового студента.</summary>
    /// <response code="201">Користувача створено (роль Student).</response>
    /// <response code="409">Email уже зайнятий.</response>
    /// <response code="422">Пароль має містити літеру й цифру.</response>
    [HttpPost("register")]
    [AllowAnonymous]
    [ProducesResponseType<UserProfileDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    public async Task<ActionResult<UserProfileDto>> Register(RegisterRequest request, CancellationToken ct)
    {
        var user = await auth.RegisterAsync(request, ct);
        return CreatedAtAction(nameof(Me), null, user);
    }

    /// <summary>Вхід: повертає access token (JWT, 15 хв) і refresh token (7 днів).</summary>
    /// <response code="401">Невірний email або пароль (однакова відповідь для обох випадків).</response>
    [HttpPost("login")]
    [AllowAnonymous]
    [ProducesResponseType<TokenResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    public async Task<ActionResult<TokenResponse>> Login(LoginRequest request, CancellationToken ct) =>
        Ok(await auth.LoginAsync(request, ct));

    /// <summary>Обміняти refresh token на нову пару токенів (ротація: старий refresh стає недійсним).</summary>
    /// <response code="401">Токен невідомий, прострочений або відкликаний. Повторне використання старого токена відкликає всю сесію.</response>
    [HttpPost("refresh")]
    [AllowAnonymous]
    [ProducesResponseType<TokenResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    public async Task<ActionResult<TokenResponse>> Refresh(RefreshRequest request, CancellationToken ct) =>
        Ok(await auth.RefreshAsync(request, ct));

    /// <summary>Вихід: відкликає поточний access token і refresh token сесії.</summary>
    [HttpPost("logout")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    public async Task<IActionResult> Logout(LogoutRequest request, CancellationToken ct)
    {
        await auth.LogoutAsync(User.GetUserId(), User.GetJti(), User.GetTokenExpiry(), request.RefreshToken, ct);
        return NoContent();
    }

    /// <summary>Профіль поточного користувача (з перевіреного токена).</summary>
    [HttpGet("me")]
    [DisableRateLimiting]
    [ProducesResponseType<UserProfileDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    public async Task<ActionResult<UserProfileDto>> Me(CancellationToken ct) =>
        Ok(await auth.GetProfileAsync(User.GetUserId(), ct));

    /// <summary>Дозволи поточного користувача (виводяться з ролі).</summary>
    [HttpGet("me/permissions")]
    [DisableRateLimiting]
    [ProducesResponseType<IReadOnlyCollection<string>>(StatusCodes.Status200OK)]
    public ActionResult<IReadOnlyCollection<string>> MyPermissions([FromServices] Application.Security.ICurrentUser current) =>
        Ok(current.Role is { } role ? Application.Security.Permissions.ForRole(role).Order().ToArray() : []);
}
