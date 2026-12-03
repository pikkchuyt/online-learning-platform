using System.ComponentModel.DataAnnotations;

using LearnHub.Application.Auth;
using LearnHub.Domain.Enums;
using LearnHub.Domain.Exceptions;
using LearnHub.Domain.Interfaces;

namespace LearnHub.Application.Users;

public sealed record ChangeRoleRequest([Required, EnumDataType(typeof(UserRole))] UserRole Role);

public interface IUserAdminService
{
    Task<IReadOnlyList<UserProfileDto>> ListAsync(CancellationToken ct = default);
    Task<UserProfileDto> ChangeRoleAsync(Guid userId, ChangeRoleRequest request, Guid actingAdminId, CancellationToken ct = default);
}

public sealed class UserAdminService(IUserRepository users, ITokenRepository tokens, TimeProvider clock) : IUserAdminService
{
    public async Task<IReadOnlyList<UserProfileDto>> ListAsync(CancellationToken ct = default)
    {
        var list = await users.ListAsync(ct);
        return [.. list.Select(u => new UserProfileDto(u.Id, u.Email, u.FullName, u.Role.ToString(), u.CreatedAt))];
    }

    public async Task<UserProfileDto> ChangeRoleAsync(Guid userId, ChangeRoleRequest request, Guid actingAdminId, CancellationToken ct = default)
    {
        if (userId == actingAdminId)
        {
            throw new BusinessRuleException("Administrators cannot change their own role.");
        }

        var user = await users.GetByIdAsync(userId, ct) ?? throw NotFoundException.For("User", userId);
        user.Role = request.Role;

        // Роль записана в JWT. Щоб нова роль запрацювала якнайшвидше, відкликаємо refresh-токени:
        // після закінчення поточного access token (≤ 15 хв) користувач увійде знову з новою роллю.
        var now = clock.GetUtcNow().UtcDateTime;
        foreach (var t in await tokens.GetActiveForUserAsync(userId, ct))
        {
            t.RevokedAt = now;
            t.RevokedReason = "role-changed";
        }

        await users.SaveChangesAsync(ct);
        return new UserProfileDto(user.Id, user.Email, user.FullName, user.Role.ToString(), user.CreatedAt);
    }
}
