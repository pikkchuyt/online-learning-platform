namespace LearnHub.Domain.Entities;

public class QuizQuestion
{
    public Guid Id { get; set; }
    public int Position { get; set; }
    public string Text { get; set; } = string.Empty;
    public List<string> Options { get; set; } = [];
    public int CorrectOptionIndex { get; set; }

    public Guid QuizId { get; set; }
    public Quiz? Quiz { get; set; }
}
