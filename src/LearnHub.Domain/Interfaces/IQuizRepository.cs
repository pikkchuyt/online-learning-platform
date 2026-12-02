using LearnHub.Domain.Entities;

namespace LearnHub.Domain.Interfaces;

public interface IQuizRepository
{
    Task<Quiz?> GetWithQuestionsAsync(Guid id, CancellationToken ct = default);
    Task AddAsync(Quiz quiz, CancellationToken ct = default);
    void Remove(Quiz quiz);
    Task SaveChangesAsync(CancellationToken ct = default);
}
