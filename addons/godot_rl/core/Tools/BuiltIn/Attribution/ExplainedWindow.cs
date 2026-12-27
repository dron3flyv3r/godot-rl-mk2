using System;
using System.Collections.Generic;
using System.Linq;

namespace GodotRL.Tools.BuiltIn;

/// <summary>The steps of an episode that are explained: all of them, or as many as can be kept around the chosen one.</summary>
sealed class ExplainedWindow
{
    /// <summary>The window moves a quarter of itself at a time, so most clicks inside it find everything explained.</summary>
    const int Moves = 4;

    readonly int _all;

    ExplainedWindow(IReadOnlyList<RecordedStep> steps, int all) => (Steps, _all) = (steps, all);

    public IReadOnlyList<RecordedStep> Steps { get; }

    public static ExplainedWindow Around(RecordedStep step, int most)
    {
        var all = step.Episode.Steps;
        if (all.Count <= most) return new ExplainedWindow(all, all.Count);
        int move = Math.Max(1, most / Moves), block = (step.Number - 1) / move * move;
        int first = Math.Clamp(block - (most - move) / 2, 0, all.Count - most);
        return new ExplainedWindow([.. all.Skip(first).Take(most)], all.Count);
    }

    /// <summary>What is not explained; empty when every step is.</summary>
    public string Note => Steps.Count == _all ? ""
        : FormattableString.Invariant($"This episode is too long to explain at once. Steps {Steps[0].Number:N0} to {Steps[^1].Number:N0} of {_all:N0} are explained, the ones around the chosen step.");
}
