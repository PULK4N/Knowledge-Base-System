namespace SandboxModule.API.Requests;

/// <summary>No thread ID starts a new thread.</summary>
public sealed record SendSandboxMessageRequest(Guid? ThreadId, string Text);
