using System.Runtime.CompilerServices;
using Godot;
using GodotRL.Diagnostics;

namespace GodotRL.Bridge;

/// <summary>
/// Hands every diagnostic the C# log reports to the GDScript log's listeners (<see cref="RLContract.Log"/>), so a tool that
/// collects diagnostics (the scene check, the editor link) sees both languages. One reported off the main thread is handed
/// over on it.
/// </summary>
internal static class DiagnosticForwarder
{
    static GDScript? _log, _diagnostic;

#pragma warning disable CA2255 // the game assembly is the application here
    [ModuleInitializer]
#pragma warning restore CA2255
    internal static void Install() => RLLog.Reported += Forward;

    static void Forward(Diagnostic diagnostic)
    {
        if (OS.GetThreadCallerId() != OS.GetMainThreadId())
        {
            Callable.From(() => Forward(diagnostic)).CallDeferred();
            return;
        }
        _log ??= GD.Load<GDScript>(RLContract.Log.LogScript);
        _diagnostic ??= GD.Load<GDScript>(RLContract.Log.DiagnosticScript);
        var made = _diagnostic.Call(RLContract.Log.Make, (int)diagnostic.Severity, diagnostic.Code.Name, diagnostic.Path, diagnostic.Message);
        _log.Call(RLContract.Log.Deliver, made);
    }
}
