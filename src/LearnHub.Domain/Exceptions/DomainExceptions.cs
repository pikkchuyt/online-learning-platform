namespace LearnHub.Domain.Exceptions;

/// <summary>Ресурс не знайдено → 404.</summary>
public sealed class NotFoundException(string message) : Exception(message)
{
    public static NotFoundException For(string resource, object id) =>
        new($"{resource} with id '{id}' was not found.");
}

/// <summary>Конфлікт стану (дублікат, унікальність) → 409.</summary>
public sealed class ConflictException(string message) : Exception(message);

/// <summary>Порушення бізнес-правила при коректному форматі запиту → 422.</summary>
public sealed class BusinessRuleException(string message) : Exception(message);
