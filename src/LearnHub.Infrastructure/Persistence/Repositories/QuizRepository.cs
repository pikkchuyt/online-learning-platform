using LearnHub.Domain.Entities;
using LearnHub.Domain.Interfaces;

using Microsoft.EntityFrameworkCore;

namespace LearnHub.Infrastructure.Persistence.Repositories;

public sealed class QuizRepository(AppDbContext db) : IQuizRepository
{
    public Task<Quiz?> GetWithQuestionsAsync(Guid id, CancellationToken ct = default) =>
        db.Quizzes
            .Include(q => q.Lesson)
            .Include(q => q.Questions)
            .FirstOrDefaultAsync(q => q.Id == id, ct);

    public async Task AddAsync(Quiz quiz, CancellationToken ct = default) => await db.Quizzes.AddAsync(quiz, ct);

    public void Remove(Quiz quiz) => db.Quizzes.Remove(quiz);

    public Task SaveChangesAsync(CancellationToken ct = default) => db.SaveChangesAsync(ct);
}
