using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using GodotRL.Diagnostics;

namespace GodotRL.Tools;

/// <summary>A loaded value and where it reports, while loading and after. A session holds it for as long as it uses the value.</summary>
sealed record LoadedInput(object Value, DiagnosticList Diagnostics);

/// <summary>
/// Loads each value once for all sessions that use it at the same time. Values are held weakly: when the last session lets go, the
/// value is garbage. A value that belongs to its tool (<see cref="ToolInputKind.IsShared"/>) is loaded for each session.
/// </summary>
static class SharedInputs
{
    static readonly Lock Gate = new();
    static readonly Dictionary<Source, Slot> Slots = [];

    public static async Task<LoadedInput> Load(ToolInputKind kind, ToolCandidate candidate, string stamp, string toolId, ToolSubject subject,
                                               CancellationToken cancellation)
    {
        LoadedInput LoadNow()
        {
            var diagnostics = new DiagnosticList();
            object value = kind.LoadValue(candidate, new ToolLoadContext(toolId, subject, diagnostics, cancellation));
            diagnostics.ThrowIfErrors();
            return new LoadedInput(value, diagnostics);
        }

        if (!kind.IsShared) return LoadNow();
        var slot = Enter(Source.Of(kind, candidate, stamp, subject));
        try
        {
            await slot.Turn.WaitAsync(cancellation);
            try
            {
                if (slot.Loaded.TryGetTarget(out var shared)) return shared;
                var loaded = LoadNow();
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

    /// <summary>All a shared load may depend on.</summary>
    sealed record Source(ToolInputKind Kind, string Key, string Stamp, string? RunFolder, string? ModelPath, string? RunsFolder, string ShownRuns)
    {
        public static Source Of(ToolInputKind kind, ToolCandidate candidate, string stamp, ToolSubject subject) =>
            new(kind, candidate.Key, stamp, subject.RunFolder, subject.ModelPath, subject.RunsFolder, string.Join('\n', subject.ShownRuns));
    }
}
