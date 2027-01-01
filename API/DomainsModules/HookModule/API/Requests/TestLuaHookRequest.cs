using System.Text.Json;

namespace HookModule.API.Requests;

public sealed record TestLuaHookRequest(string Script, JsonElement Event, JsonElement State);
