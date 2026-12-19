using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using GodotRL.Diagnostics;
using GodotRL.Testing;

namespace GodotRL.Distributed.Calibration;

/// <summary>
/// The copy-isolation check: copy 0 of a scene must play the same whether it runs alone or next to other copies, when the
/// seed and the actions (<see cref="ScriptedActions"/>) are the same. It compares a trace of a worker with one copy with a
/// trace of a worker with several (<see cref="CopyTrace"/>); a difference beyond float noise means the copies reach each
/// other: bodies in one physics space within reach of each other, or state shared between copies (a static or autoload
/// variable, a shared resource, the global random generator). Only informs the layout search (<see cref="LayoutSearch"/>);
/// it never changes a setting.
/// </summary>
public static class CopyIsolation
{
    public static readonly DiagnosticCode CopiesLeak = new("multiprocess.copies_leak", Severity.Warning,
        "The game copies of one worker reach each other (copy 0 played differently next to the other copies than alone), so Auto keeps one copy per worker.",
        "Keep each copy to itself: space the copies further apart (RLArenaCopies spacing), give each copy its own physics space (a SubViewport with its own World2D or World3D), and keep game state per copy instead of in static or autoload variables (use RL.rng_for for randomness). Or set Copies Per Worker to Fixed 1.");

    public static readonly DiagnosticCode Inconclusive = new("multiprocess.isolation_inconclusive", Severity.Info,
        "Calibration could not check whether the game copies of one worker reach each other, so it trusted them.",
        "Make the game replay the same from its seed (randomness through RL.rng_for, no wall-clock time in game logic), then recalibrate; or, if the copies may touch, set Copies Per Worker to Fixed 1.");

    /// <summary>The verdict for a worker with <paramref name="copies"/> copies, from its trace and the trace of a worker with one copy.</summary>
    public static IsolationVerdict Judge(CopyTrace alone, CopyTrace together, int copies, Tolerance tolerance)
    {
        ArgumentNullException.ThrowIfNull(alone);
        ArgumentNullException.ThrowIfNull(together);
        if (!alone.Complete || !together.Complete)
            return IsolationVerdict.Inconclusive("the isolation probe of a trial did not finish its ticks in time");
        if (alone.Tracks.Count == 0) return IsolationVerdict.Unchecked;
        var divergences = Divergences(alone, together, tolerance);
        if (divergences.Count == 0) return IsolationVerdict.Isolated;
        var nodes = divergences.Select(d => d.Copies).Distinct().ToList();
        return IsolationVerdict.Leak(
            $"copy 0 of {string.Join(", ", nodes)} played differently next to {copies - 1} other {(copies == 2 ? "copy" : "copies")} than alone: "
            + string.Join("; ", divergences.Select(d => d.Describe())));
    }

    /// <summary>The first divergence of each copies node, in the order of <paramref name="expected"/>'s tracks; empty when the traces match.</summary>
    public static IReadOnlyList<CopyDivergence> Divergences(CopyTrace expected, CopyTrace actual, Tolerance tolerance)
    {
        var found = new List<CopyDivergence>();
        foreach (var track in expected.Tracks)
        {
            if (found.Any(d => d.Copies == track.Copies)) continue;
            if (FirstDivergence(track, actual.Find(track.Copies, track.Agent), tolerance) is { } divergence) found.Add(divergence);
        }
        foreach (var track in actual.Tracks)
            if (expected.Find(track.Copies, track.Agent) is null && !found.Any(d => d.Copies == track.Copies))
                found.Add(new CopyDivergence(track.Copies, track.Agent, -1, "it decided only next to the other copies"));
        return found;
    }

    /// <summary>Where <paramref name="actual"/> first leaves <paramref name="expected"/>; null when they match.</summary>
    public static CopyDivergence? FirstDivergence(CopyTrack expected, CopyTrack? actual, Tolerance tolerance)
    {
        ArgumentNullException.ThrowIfNull(expected);
        if (actual is null) return new CopyDivergence(expected.Copies, expected.Agent, -1, "it did not decide next to the other copies");
        int shared = Math.Min(expected.Decisions, actual.Decisions);
        for (int decision = 0; decision < shared; decision++)
        {
            int at = tolerance.FirstMismatch(actual.Decision(decision), expected.Decision(decision));
            if (at >= 0)
                return new CopyDivergence(expected.Copies, expected.Agent, decision,
                    string.Create(CultureInfo.InvariantCulture,
                        $"{(at == 0 ? "reward" : "observation")} {actual.Decision(decision)[at]:G6} instead of {expected.Decision(decision)[at]:G6}"));
        }
        if (expected.Decisions != actual.Decisions)
            return new CopyDivergence(expected.Copies, expected.Agent, shared,
                $"{actual.Decisions} decisions instead of {expected.Decisions}");
        return null;
    }
}
