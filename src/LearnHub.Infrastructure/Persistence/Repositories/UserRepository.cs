using LearnHub.Domain.Entities;
using LearnHub.Domain.Interfaces;

using Microsoft.EntityFrameworkCore;

namespace LearnHub.Infrastructure.Persistence.Repositories;

public sealed class UserRepository(AppDbContext db) : IUserRepository
{
    public Task<User?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        db.Users.FirstOrDefaultAsync(u => u.Id == id, ct);

    public Task<bool> ExistsAsync(Guid id, CancellationToken ct = default) =>
        db.Users.AnyAsync(u => u.Id == id, ct);
}
