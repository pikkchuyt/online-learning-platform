namespace LearnHub.Domain.Exceptions;

/// <summary>Невірні облікові дані або недійсний токен → 401.</summary>
public sealed class UnauthorizedException(string message) : Exception(message);

/// <summary>Користувач відомий, але дія йому заборонена → 403.</summary>
public sealed class ForbiddenException(string message) : Exception(message);
