using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using GodotRL.NN.Graphs;
using GodotRL.NN.Tracing;

namespace GodotRL.NN.Networks;

/// <summary>
/// An exception a C# network script threw while it was traced, as <c>network.script_error</c> at the script's line:
/// the innermost frame with a source line outside the plugin (the script, or a module of the game's own). The plugin
/// is its core assembly and every file in its folder, so its runtime and training code, which a game compiles into its
/// own assembly, count too. An exception the plugin raised that is no complaint about an argument may be the plugin's
/// bug, so its stack trace is kept in the message.
/// </summary>
internal static class ScriptErrors
{
    static readonly string PluginFolder = PluginFolderOf();

    public static NetworkTraceException Of(Exception error, Type network)
    {
        ArgumentNullException.ThrowIfNull(error);
        ArgumentNullException.ThrowIfNull(network);
        var frames = new StackTrace(error, fNeedFileInfo: true).GetFrames();
        var source = frames.Where(f => !IsPlugin(f) && f.GetFileName() is { Length: > 0 })
            .Select(f => new SourceLocation(SourcePaths.Of(f.GetFileName()!), f.GetFileLineNumber())).FirstOrDefault();
        string at = source is null ? "" : $" at {source}";
        string message = $"{network.Name} threw {error.GetType().Name}{at} while it was traced: {error.Message}";
        if (frames.FirstOrDefault() is { } thrower && IsPlugin(thrower) && error is not ArgumentException)
            message += $" It was raised inside GodotRL, which may be a GodotRL bug; please report it with this stack trace:{Environment.NewLine}{error.StackTrace}";
        return NetworkTraceException.Of(TraceCodes.ScriptError, source?.ToString() ?? network.Name, message, "", source);
    }

    static bool IsPlugin(StackFrame frame) =>
        frame.GetMethod()?.DeclaringType?.Assembly == typeof(ScriptErrors).Assembly
        || frame.GetFileName() is { Length: > 0 } file && Normalized(file).StartsWith(PluginFolder, StringComparison.Ordinal);

    /// <summary>The plugin's folder as this file was compiled from (<c>…/addons/godot_rl/</c>).</summary>
    static string PluginFolderOf([CallerFilePath] string file = "") =>
        Normalized(Path.GetFullPath(Path.Combine(Path.GetDirectoryName(file)!, "..", "..", ".."))).TrimEnd('/') + "/";

    static string Normalized(string path) => path.Replace('\\', '/');
}
