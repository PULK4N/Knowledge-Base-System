namespace SharedModule.Lua;

public sealed class LuaTimeoutException(TimeSpan limit)
    : Exception($"The Lua script ran longer than {limit.TotalSeconds:0.###} seconds.")
{
    public TimeSpan Limit { get; } = limit;
}
