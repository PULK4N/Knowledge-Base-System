using System.Diagnostics;
using MoonSharp.Interpreter;

namespace SharedModule.Lua;

/// <summary>
/// Runs administrator-written Lua without io, os, load or file access. Everything else a script
/// may do is a C# function the caller adds to <see cref="Script.Globals"/>.
/// </summary>
public static class LuaSandbox
{
    private const CoreModules Modules = CoreModules.Preset_HardSandbox & ~CoreModules.LoadMethods;

    /// <summary>How many Lua instructions run between two checks of the time limit.</summary>
    private const int InstructionsPerCheck = 1000;

    public static Script Create() => new(Modules);

    /// <summary>Loads the code and returns its global function, or nil when it defines none.</summary>
    public static DynValue LoadFunction(
        Script script, string code, string functionName, TimeSpan limit, CancellationToken cancellationToken)
    {
        Call(script, script.LoadString(code), [], limit, cancellationToken);
        var function = script.Globals.Get(functionName);
        return function.Type == DataType.Function ? function : DynValue.Nil;
    }

    /// <summary>Calls a Lua function; a limit of zero means no limit.</summary>
    /// <exception cref="LuaTimeoutException">The function ran longer than the limit.</exception>
    public static DynValue Call(
        Script script, DynValue function, List<DynValue> arguments, TimeSpan limit, CancellationToken cancellationToken)
    {
        var coroutine = script.CreateCoroutine(function).Coroutine;
        coroutine.AutoYieldCounter = InstructionsPerCheck;

        var stopwatch = Stopwatch.StartNew();
        var result = coroutine.Resume(arguments.ToArray());
        while (coroutine.State is CoroutineState.Suspended or CoroutineState.ForceSuspended)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (limit > TimeSpan.Zero && stopwatch.Elapsed > limit)
                throw new LuaTimeoutException(limit);
            result = coroutine.Resume();
        }

        return result;
    }
}
