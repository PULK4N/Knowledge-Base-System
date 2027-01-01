namespace HookModule.API.Requests;

public sealed record CreateLuaHookRequest(string Name, string EventName, string Script, bool IsEnabled);
