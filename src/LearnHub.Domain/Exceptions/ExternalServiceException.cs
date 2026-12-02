namespace LearnHub.Domain.Exceptions;

/// <summary>Зовнішній сервіс недоступний або не відповів вчасно → 503.</summary>
public sealed class ExternalServiceException(string message, Exception? inner = null) : Exception(message, inner);
