namespace LearnHub.Domain.Exceptions;

/// <summary>Файл неприпустимого типу → 415.</summary>
public sealed class UnsupportedFileException(string message) : Exception(message);

/// <summary>Файл завеликий → 413.</summary>
public sealed class FileTooLargeException(string message) : Exception(message);
