namespace ProjectModule.Application.Exceptions;

/// <summary>A sandbox did not do what was asked. The message is shown to the user.</summary>
public abstract class SandboxServerException(string message, Exception? inner) : Exception(message, inner);
