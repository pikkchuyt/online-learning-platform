using LearnHub.Domain.Enums;

namespace LearnHub.Domain.Entities;

/// <summary>Тривала операція, що виконується у фоні; клієнт опитує її стан за Id.</summary>
public class BackgroundJob
{
    public Guid Id { get; set; }
    public string Type { get; set; } = string.Empty;
    public JobStatus Status { get; set; } = JobStatus.Queued;

    /// <summary>Ідентифікатор сутності, над якою працює задача (наприклад, Enrollment).</summary>
    public Guid TargetId { get; set; }

    public Guid? ResultId { get; set; }
    public string? Error { get; set; }
    public int Attempts { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
}
