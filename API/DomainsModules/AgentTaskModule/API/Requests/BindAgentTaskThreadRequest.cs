namespace AgentTaskModule.API.Requests;

public sealed record BindAgentTaskThreadRequest(Guid RootTaskId, Guid TaskId, Guid ThreadId);
