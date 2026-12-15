using LearnHub.Api.Auth;
using LearnHub.Application.Auth;
using LearnHub.Application.Security;
using LearnHub.Application.Users;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LearnHub.Api.Controllers;

/// <summary>Адміністрування користувачів (лише роль Admin).</summary>
[ApiController]
[Route("api/admin/users")]
[Authorize(Policy = Permissions.UsersManage)]
[Tags("Admin")]
public sealed class AdminUsersController(IUserAdminService admin) : ControllerBase
{
    /// <summary>Усі користувачі.</summary>
    /// <response code="401">Немає токена.</response>
    /// <response code="403">Користувач не адміністратор.</response>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<UserProfileDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    public async Task<ActionResult<IReadOnlyList<UserProfileDto>>> List(CancellationToken ct) =>
        Ok(await admin.ListAsync(ct));

    /// <summary>Змінити роль користувача (наприклад, зробити студента викладачем).</summary>
    /// <remarks>Refresh-токени користувача відкликаються, щоб нова роль потрапила в наступний токен.</remarks>
    [HttpPut("{id:guid}/role")]
    [ProducesResponseType<UserProfileDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    public async Task<ActionResult<UserProfileDto>> ChangeRole(Guid id, ChangeRoleRequest request, CancellationToken ct) =>
        Ok(await admin.ChangeRoleAsync(id, request, User.GetUserId(), ct));
}
