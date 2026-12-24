namespace ProjectModule.API.Requests;

/// <summary>No thread ID starts a new session. Interrupt stops the running turn before the text is sent.</summary>
public sealed record SendSandboxMessageRequest(Guid? ThreadId, string Text, bool Interrupt);
