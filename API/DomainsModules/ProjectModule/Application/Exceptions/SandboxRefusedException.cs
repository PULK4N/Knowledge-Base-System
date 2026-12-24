namespace ProjectModule.Application.Exceptions;

public sealed class SandboxRefusedException(string message) : SandboxServerException(message, null);
