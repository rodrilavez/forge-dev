namespace Forge.Infrastructure.Contracts;

/// <summary>Base for errors the front doors translate: 404, 409 or 400 in REST, a plain message in MCP.</summary>
public abstract class ForgeException(string message) : Exception(message);

public sealed class NotFoundException(string message) : ForgeException(message);

public sealed class ConflictException(string message) : ForgeException(message);

public sealed class ValidationException(string message) : ForgeException(message);
