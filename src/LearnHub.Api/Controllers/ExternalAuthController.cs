using System.Security.Claims;

using LearnHub.Api.Auth;
using LearnHub.Api.Extensions;
using LearnHub.Application.Auth;
using LearnHub.Domain.Exceptions;

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace LearnHub.Api.Controllers;

/// <summary>
/// Вхід через зовнішнього провайдера (OAuth 2.0 authorization code flow + PKCE).
/// 1) фронтенд відкриває GET /api/auth/external/github?returnUrl=…;
/// 2) API перенаправляє на GitHub (client_id, state, code_challenge);
/// 3) GitHub повертає code на /api/auth/external/github/callback — його обробляє OAuth-middleware
///    (обмін code + code_verifier + client_secret на токен, запит профілю);
/// 4) /api/auth/external/complete знаходить або створює користувача і повертає на фронтенд одноразовий код;
/// 5) фронтенд обмінює код на наші access/refresh токени через POST /api/auth/external/exchange.
/// </summary>
[ApiController]
[Route("api/auth/external")]
[Tags("Auth")]
[AllowAnonymous]
[EnableRateLimiting(SecurityExtensions.AuthRateLimitPolicy)]
public sealed class ExternalAuthController(
    IAuthService auth,
    ExternalLoginCodes codes,
    IAuthenticationSchemeProvider schemes,
    IOptions<CorsSettings> cors) : ControllerBase
{
    /// <summary>Доступні зовнішні провайдери (ті, для яких налаштовано ClientId і ClientSecret).</summary>
    [HttpGet("providers")]
    [ProducesResponseType<IReadOnlyCollection<string>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyCollection<string>>> Providers()
    {
        var all = await schemes.GetRequestHandlerSchemesAsync();
        return Ok(all.Select(s => s.Name.ToLowerInvariant()).ToArray());
    }

    /// <summary>Почати вхід через провайдера: 302 на сторінку авторизації провайдера.</summary>
    /// <param name="provider">Назва провайдера, наприклад <c>github</c>.</param>
    /// <param name="returnUrl">Адреса фронтенду, куди повернути користувача (лише origin-и з Cors:AllowedOrigins).</param>
    /// <response code="302">Перенаправлення на провайдера.</response>
    /// <response code="400">returnUrl не належить дозволеному фронтенду.</response>
    /// <response code="404">Провайдер не налаштований.</response>
    [HttpGet("{provider}")]
    [ProducesResponseType(StatusCodes.Status302Found)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<IActionResult> Challenge(string provider, [FromQuery] string? returnUrl)
    {
        var scheme = await FindSchemeAsync(provider)
            ?? throw new NotFoundException($"External provider '{provider}' is not configured.");

        if (!ExternalAuthSetup.IsAllowedReturnUrl(returnUrl, cors.Value))
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "Invalid returnUrl",
                detail: "returnUrl must be an absolute URL of an allowed frontend origin.");
        }

        var properties = new AuthenticationProperties { RedirectUri = Url.Action(nameof(Complete)) };
        properties.Items[ExternalAuthSetup.ReturnUrlItem] = returnUrl;
        return Challenge(properties, scheme);
    }

    /// <summary>
    /// Завершення входу (сюди OAuth-middleware повертає браузер після успішного callback).
    /// Перенаправляє на returnUrl з одноразовим кодом <c>?code=…</c> (60 с).
    /// </summary>
    [HttpGet("complete")]
    [ApiExplorerSettings(IgnoreApi = true)]
    public async Task<IActionResult> Complete(CancellationToken ct)
    {
        var result = await HttpContext.AuthenticateAsync(ExternalAuthSetup.ExternalScheme);
        await HttpContext.SignOutAsync(ExternalAuthSetup.ExternalScheme); // тимчасова cookie більше не потрібна

        if (!result.Succeeded || result.Principal is null
            || result.Properties?.Items.TryGetValue(ExternalAuthSetup.ReturnUrlItem, out var returnUrl) != true
            || !ExternalAuthSetup.IsAllowedReturnUrl(returnUrl, cors.Value))
        {
            throw new UnauthorizedException("External login session is missing or expired.");
        }

        var principal = result.Principal;
        var identity = new ExternalIdentity(
            // OAuth-обробник позначає identity назвою своєї схеми ("GitHub").
            Provider: principal.Identity?.AuthenticationType ?? throw new UnauthorizedException("Unknown external provider."),
            ProviderKey: principal.FindFirstValue(ClaimTypes.NameIdentifier) ?? throw new UnauthorizedException("Provider did not return user id."),
            Email: principal.FindFirstValue(ClaimTypes.Email),
            EmailVerified: principal.FindFirstValue(ExternalAuthSetup.EmailVerifiedClaim) == "true",
            DisplayName: principal.FindFirstValue(ClaimTypes.Name));

        try
        {
            var userId = await auth.ResolveExternalUserAsync(identity, ct);
            var code = await codes.CreateAsync(userId, ct);
            return Redirect(ExternalAuthSetup.QueryAppend(returnUrl!, "code", code));
        }
        catch (BusinessRuleException)
        {
            return Redirect(ExternalAuthSetup.QueryAppend(returnUrl!, "error", "email_not_verified"));
        }
    }

    /// <summary>Обміняти одноразовий код на access/refresh токени LearnHub.</summary>
    /// <response code="401">Код невідомий, прострочений або вже використаний.</response>
    [HttpPost("exchange")]
    [ProducesResponseType<TokenResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    public async Task<ActionResult<TokenResponse>> Exchange(ExternalExchangeRequest request, CancellationToken ct)
    {
        var userId = await codes.RedeemAsync(request.Code, ct)
            ?? throw new UnauthorizedException("Login code is invalid, expired or already used.");
        return Ok(await auth.IssueForUserAsync(userId, ct));
    }

    private async Task<string?> FindSchemeAsync(string provider)
    {
        var all = await schemes.GetRequestHandlerSchemesAsync();
        return all.FirstOrDefault(s => string.Equals(s.Name, provider, StringComparison.OrdinalIgnoreCase))?.Name;
    }
}
