using System.Runtime.CompilerServices;
using Godot;
using GodotRL.Diagnostics;

namespace GodotRL.Bridge;

/// <summary>Routes <see cref="RLLog"/> to Godot's output (print, warning, error) when the game assembly loads.</summary>
internal static class GodotLogWriter
{
#pragma warning disable CA2255 // the game assembly is the application here
    [ModuleInitializer]
#pragma warning restore CA2255
    internal static void Install() => RLLog.Writer = Write;

    static void Write(Severity severity, string line)
    {
        switch (severity)
        {
            case Severity.Error: GD.PushError(line); break;
            case Severity.Warning: GD.PushWarning(line); break;
            default: GD.Print(line); break;
        }
    }
}
