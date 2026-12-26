using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using GodotRL.Diagnostics;

namespace GodotRL.Tools;

/// <summary>A loaded value and what its loading reported. A session holds it for as long as it uses the value.</summary>
sealed record LoadedInput(object Value, IReadOnlyList<Diagnostic> Problems);

/// <summary>
/// Loads each value once for all sessions that use it at the same time. Values are held weakly: when the last session lets go, the
/// value is garbage.
/// </summary>
static class SharedInputs
{
    static readonly Lock Gate = new();
    static readonly Dictionary<Source, Slot> Slots = [];

    public static async Task<LoadedInput> Load(ToolInputKind kind, ToolCandidate candidate, string stamp, string toolId, ToolSubject subject,
                                               CancellationToken cancellation)
    {
        var slot = Enter(Source.Of(kind, candidate, stamp, toolId, subject));
        try
        {
            await slot.Turn.WaitAsync(cancellation);
            try
            {
                if (slot.Loaded.TryGetTarget(out var shared)) return shared;
                var diagnostics = new DiagnosticList();
                object value = kind.LoadValue(candidate, new ToolLoadContext(toolId, subject, diagnostics, cancellation));
                diagnostics.ThrowIfErrors();
                var loaded = new LoadedInput(value, diagnostics.All);
                slot.Loaded.SetTarget(loaded);
                return loaded;
            }
            finally { slot.Turn.Release(); }
        }
        finally
        {
            lock (Gate) slot.Users--;
        }
    }

    static Slot Enter(Source source)
    {
        lock (Gate)
        {
            foreach (var (unused, _) in Slots.Where(s => s.Value.IsUnused).ToArray()) Slots.Remove(unused);
            if (!Slots.TryGetValue(source, out var slot)) Slots.Add(source, slot = new Slot());
            slot.Users++;
            return slot;
        }
    }

    sealed class Slot
    {
        public readonly SemaphoreSlim Turn = new(1);
        public readonly WeakReference<LoadedInput> Loaded = new(null!);
        public int Users;
        public bool IsUnused => Users == 0 && !Loaded.TryGetTarget(out _);
    }

    /// <summary>All a load may depend on. An input without a picker may be a service made for one tool (its storage), so tools do not share those.</summary>
    sealed record Source(ToolInputKind Kind, string Key, string Stamp, string? ToolId, string? RunFolder, string? ModelPath, string ShownRuns)
    {
        public static Source Of(ToolInputKind kind, ToolCandidate candidate, string stamp, string toolId, ToolSubject subject) =>
            new(kind, candidate.Key, stamp, kind.HasPicker ? null : toolId, subject.RunFolder, subject.ModelPath, string.Join('\n', subject.ShownRuns));
    }
}
