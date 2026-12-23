using System;
using System.Collections.Generic;
using GodotRL.Models;
using GodotRL.State;

namespace GodotRL.Training.Session;

/// <summary>Keeps the best model (and each stage's best) by an <see cref="IProgressRanking"/>.</summary>
public sealed class BestModelKeeper(RunFolder? folder, IProgressRanking ranking) : IStateful
{
    readonly SortedDictionary<int, ProgressReading> _bestByStage = new();

    public RunFolder? Folder { get; } = folder;
    public IProgressRanking Ranking { get; } = ranking;
    public ProgressReading? Best { get; private set; }

    /// <summary>
    /// True when the reading is the new best. The model is written then, unless <paramref name="export"/> gives null
    /// (an export that failed its check; the file on disk stays as it was).
    /// </summary>
    public bool Offer(in ProgressReading reading, Func<ModelFile?> export)
    {
        ArgumentNullException.ThrowIfNull(export);
        bool best = Best is not { } current || Ranking.IsBetter(reading, current);
        int stage = reading.Stage.Index;
        bool stageBest = !reading.Stage.IsNone && (!_bestByStage.TryGetValue(stage, out var kept) || Ranking.IsBetter(reading, kept));
        if (!best && !stageBest) return false;
        var model = Folder is null ? null : export();
        if (best)
        {
            Best = reading;
            if (model is not null) Folder!.WriteModel(RunFolder.Best, model);
        }
        if (stageBest)
        {
            _bestByStage[stage] = reading;
            if (model is not null) Folder!.WriteModel(RunFolder.BestOfStage(stage), model);
        }
        return best;
    }

    public void Save(StateWriter w)
    {
        if (Best is { } best) best.Save(w.Child("best"));
        w.Ints("stages", [.. _bestByStage.Keys]);
        foreach (var (stage, reading) in _bestByStage) reading.Save(w.Child($"stage_{stage}"));
    }

    public void Load(StateReader r)
    {
        Best = r.HasChild("best") ? ProgressReading.Load(r.Child("best")) : null;
        _bestByStage.Clear();
        foreach (int stage in r.Ints("stages")) _bestByStage[stage] = ProgressReading.Load(r.Child($"stage_{stage}"));
    }
}
