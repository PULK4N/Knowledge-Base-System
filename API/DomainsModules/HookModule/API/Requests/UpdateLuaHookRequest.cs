namespace HookModule.API.Requests;

public sealed record UpdateLuaHookRequest(string Name, string EventName, string Script);
