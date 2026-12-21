using System;
using System.Globalization;
using GodotRL.Diagnostics;

namespace GodotRL.Distributed.Calibration;

/// <summary>
/// The scene check's advice to add an <c>RLMultiProcess</c> node, from <see cref="StepTiming"/> and the cores: when the game
/// itself takes most of each tick and cores sit idle, more processes would run more of it at once. Only advice: nothing
/// ever switches on by itself, and the check does not calibrate (it stays quick).
/// </summary>
public static class WorkerSuggestion
{
    public static readonly DiagnosticCode SuggestWorkers = new("multiprocess.suggest_workers", Severity.Info,
        "Most of each step is spent in the game itself (physics and scripts) while this machine has idle cores, so training with more processes could collect steps faster.",
        "Add an RLMultiProcess node under RLAcademy (Create Node). Workers is Auto: the first run measures a few layouts and keeps the fastest. Nothing changes until you add it.");

    /// <summary>The fewest ticks the check must have measured for its timing to count.</summary>
    public const int MinTicks = 30;
    /// <summary>The game's share of a tick from which it dominates.</summary>
    public const double GameShareThreshold = 0.6;
    /// <summary>Idle cores (not counting the one the learner needs) from which more processes can help.</summary>
    public const int MinIdleCores = 2;

    /// <summary>Idle cores of a one-process run: one core runs it, one is kept for the learner.</summary>
    public static int IdleCores(int cores) => Math.Max(0, cores - 2);

    public static bool ShouldSuggest(in StepTiming timing, int cores) =>
        timing.Ticks >= MinTicks && timing.GameShare >= GameShareThreshold && IdleCores(cores) >= MinIdleCores;

    /// <summary>
    /// Adds <see cref="SuggestWorkers"/> to <paramref name="diagnostics"/> when <see cref="ShouldSuggest"/>; returns whether it
    /// did. The message reads the same under every culture ("100% of each step …").
    /// </summary>
    public static bool Advise(in StepTiming timing, int cores, DiagnosticList diagnostics)
    {
        if (!ShouldSuggest(timing, cores)) return false;
        diagnostics.Info(SuggestWorkers, "", string.Create(CultureInfo.InvariantCulture,
            $"{timing.GameShare * 100:0}% of each step is spent in the game and {IdleCores(cores)} of {cores} cores are idle; training with workers could be faster."));
        return true;
    }
}
