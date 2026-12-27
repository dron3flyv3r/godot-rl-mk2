using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using GodotRL.Tensors;

namespace GodotRL.Tools;

/// <summary>
/// How much an action needs each filter or unit of a layer: how much it changes, on average over a recording, when that one is switched off. For values
/// this is a length in agent units, for a choice the share of the probability that goes elsewhere. What the model remembers is held fixed.
/// </summary>
public sealed record UnitAblation(LayerRef Layer, ActionRef Action, IReadOnlyList<float> Changes)
{
    public const int UsualSteps = 100;

    /// <summary>The units, the most needed first.</summary>
    public IReadOnlyList<int> MostNeeded { get; } = [.. Enumerable.Range(0, Changes.Count).OrderByDescending(unit => Changes[unit])];

    /// <summary>Over at most <paramref name="most"/> steps, evenly spread. The recording is one the model reads as it is (<see cref="Recording.ReadBy"/>).</summary>
    public static UnitAblation Of(ModelNetwork model, LayerRef layer, ActionRef action, Recording recording, int most = UsualSteps,
                                  Action<double>? progress = null, CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(recording);
        var output = ExplainedOutput.Of(model, action);
        var steps = recording.Sample(most);
        var batches = steps.Chunk(RowBatches.MostRows(recording.Observations.TotalSize))
            .Select(chunk => (Rows: recording.Rows(chunk), Memory: model.MemoryBefore(chunk, recording, cancellation), Masks: recording.Masks(chunk))).ToArray();
        using var noGrad = Autograd.NoGrad();
        var whole = batches.Select(batch => model.Pass(batch.Rows, batch.Memory).Parameters).ToArray();
        var changes = new float[model.UnitsOf(layer)];
        var arena = new TensorArena();
        for (int unit = 0; unit < changes.Length; unit++)
        {
            cancellation.ThrowIfCancellationRequested();
            var without = model.Without(layer, unit);
            double sum = 0;
            for (int b = 0; b < batches.Length; b++)
            {
                using var scope = arena.Begin();
                sum += output.ActionChanges(whole[b], without.Pass(batches[b].Rows, batches[b].Memory).Parameters, batches[b].Masks).Sum(change => (double)change);
            }
            changes[unit] = (float)(sum / steps.Count);
            progress?.Invoke((unit + 1.0) / changes.Length);
        }
        return new UnitAblation(layer, action, changes);
    }
}
