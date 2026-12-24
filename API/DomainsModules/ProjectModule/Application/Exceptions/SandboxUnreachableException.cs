namespace ProjectModule.Application.Exceptions;

public sealed class SandboxUnreachableException(string message, Exception inner)
    : SandboxServerException(message, inner);
