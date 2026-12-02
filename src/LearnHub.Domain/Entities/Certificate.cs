namespace LearnHub.Domain.Entities;

/// <summary>Сертифікат про завершення курсу.</summary>
public class Certificate
{
    public Guid Id { get; set; }
    public string Number { get; set; } = string.Empty;
    public string StoredFileName { get; set; } = string.Empty;
    public DateTime IssuedAt { get; set; }

    public Guid EnrollmentId { get; set; }
    public Enrollment? Enrollment { get; set; }
}
