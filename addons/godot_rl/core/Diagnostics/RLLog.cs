using System;
using System.Collections.Generic;

namespace GodotRL.Diagnostics;

/// <summary>
/// GodotRL's log for C#. Messages start with <c>GodotRL: </c>, and a diagnostic reported here also shows in the scene
/// check. <para>The one logger of the core: it owns the prefix and the once-only rule; Godot swaps the writer.</para>
/// </summary>
public static class RLLog
{
    /// <summary>What every message starts with.</summary>
    public const string Prefix = "GodotRL: ";

    static readonly object Gate = new();
    static readonly HashSet<(DiagnosticCode, string)> Seen = new();

    /// <summary>Where messages go. Console by default; the Godot runtime installs a GD.* writer.</summary>
    public static Action<Severity, string> Writer { get; set; } = static (severity, message) =>
        (severity == Severity.Info ? Console.Out : Console.Error).WriteLine(message);

    /// <summary>Writes a line. It is no diagnostic: the scene check does not see it.</summary>
    public static void Info(string message) => Writer(Severity.Info, Prefix + message);
    /// <summary>Writes a warning. It is no diagnostic: the scene check does not see it.</summary>
    public static void Warn(string message) => Writer(Severity.Warning, Prefix + message);
    /// <summary>Writes an error. It is no diagnostic: the scene check does not see it.</summary>
    public static void Error(string message) => Writer(Severity.Error, Prefix + message);

    /// <summary>
    /// Every diagnostic reported (<see cref="Report"/>, <see cref="WarnOnce"/>, <see cref="ErrorOnce"/>), for tools that
    /// collect them. <para>The Godot runtime forwards each to the GDScript log's listeners.</para>
    /// </summary>
    public static event Action<Diagnostic>? Reported;

    /// <summary>Writes a diagnostic and raises <see cref="Reported"/>, every time it is called.</summary>
    public static void Report(Diagnostic diagnostic)
    {
        Writer(diagnostic.Severity, Prefix + diagnostic);
        Reported?.Invoke(diagnostic);
    }

    /// <summary>Reports a warning the first time this code is seen at this path, and stays quiet after that.</summary>
    public static void WarnOnce(DiagnosticCode code, string message, string path = "") =>
        Once(Severity.Warning, code, message, path);

    /// <summary>Like <see cref="WarnOnce"/>, for an error.</summary>
    public static void ErrorOnce(DiagnosticCode code, string message, string path = "") =>
        Once(Severity.Error, code, message, path);

    /// <summary>True when <paramref name="code"/> has not been reported for <paramref name="path"/> yet.</summary>
    public static bool IsNew(DiagnosticCode code, string path = "")
    {
        lock (Gate) return !Seen.Contains((code, path));
    }

    // docs: internal
    /// <summary>Forgets every once-only report.</summary>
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
