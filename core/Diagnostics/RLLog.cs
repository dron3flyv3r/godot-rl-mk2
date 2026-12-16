using System;
using System.Collections.Generic;

namespace GodotRL.Diagnostics;

/// <summary>The one logger of the core. Owns the prefix and the once-only rule; Godot swaps the writer.</summary>
public static class RLLog
{
    public const string Prefix = "GodotRL: ";

    static readonly object Gate = new();
    static readonly HashSet<(DiagnosticCode, string)> Seen = new();

    /// <summary>Where messages go. Console by default; the Godot runtime installs a GD.* writer.</summary>
    public static Action<Severity, string> Writer { get; set; } = static (severity, message) =>
        (severity == Severity.Info ? Console.Out : Console.Error).WriteLine(message);

    public static void Info(string message) => Writer(Severity.Info, Prefix + message);
    public static void Warn(string message) => Writer(Severity.Warning, Prefix + message);
    public static void Error(string message) => Writer(Severity.Error, Prefix + message);

    /// <summary>
    /// Every diagnostic reported (<see cref="Report"/>, <see cref="WarnOnce"/>, <see cref="ErrorOnce"/>), for tools that
    /// collect them; the Godot runtime forwards each to the GDScript log's listeners.
    /// </summary>
    public static event Action<Diagnostic>? Reported;

    public static void Report(Diagnostic diagnostic)
    {
        Writer(diagnostic.Severity, Prefix + diagnostic);
        Reported?.Invoke(diagnostic);
    }

    public static void WarnOnce(DiagnosticCode code, string message, string path = "") =>
        Once(Severity.Warning, code, message, path);

    public static void ErrorOnce(DiagnosticCode code, string message, string path = "") =>
        Once(Severity.Error, code, message, path);

    /// <summary>True when <paramref name="code"/> has not been reported for <paramref name="path"/> yet.</summary>
    public static bool IsNew(DiagnosticCode code, string path = "")
    {
        lock (Gate) return !Seen.Contains((code, path));
    }

    /// <summary>Forgets every once-only report; called when a run starts.</summary>
    public static void ResetOnce()
    {
        lock (Gate) Seen.Clear();
    }

    static void Once(Severity severity, DiagnosticCode code, string message, string path)
    {
        lock (Gate)
            if (!Seen.Add((code, path))) return;
        Report(new Diagnostic(severity, code, path, message));
    }
}
