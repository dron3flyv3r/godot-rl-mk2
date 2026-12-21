using System;
using System.Diagnostics;
using GodotRL.NN.Graphs;
using GodotRL.NN.Tracing;

namespace GodotRL.NN.Networks;

/// <summary>
/// An exception a C# network script threw while it was traced, as <c>network.script_error</c> at the script's line:
/// the innermost frame outside the plugin that has a source line (the script, or a module of the game's own).
/// </summary>
internal static class ScriptErrors
{
    public static NetworkTraceException Of(Exception error, Type network)
    {
        ArgumentNullException.ThrowIfNull(error);
        ArgumentNullException.ThrowIfNull(network);
        var source = ScriptLine(error);
        string at = source is null ? "" : $" at {source}";
        return NetworkTraceException.Of(TraceCodes.ScriptError, source?.ToString() ?? network.Name,
            $"{network.Name} threw {error.GetType().Name}{at} while it was traced: {error.Message}", "", source);
    }

    static SourceLocation? ScriptLine(Exception error)
    {
        var plugin = typeof(ScriptErrors).Assembly;
        foreach (var frame in new StackTrace(error, fNeedFileInfo: true).GetFrames())
        {
            if (frame.GetMethod()?.DeclaringType?.Assembly == plugin || frame.GetFileName() is not { Length: > 0 } file) continue;
            return new SourceLocation(SourcePaths.Of(file), frame.GetFileLineNumber());
        }
        return null;
    }
}
