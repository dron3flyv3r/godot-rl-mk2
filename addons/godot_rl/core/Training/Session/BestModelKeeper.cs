using System;
using System.Collections.Generic;
using GodotRL.Models;
using GodotRL.State;

namespace GodotRL.Training.Session;

/// <summary>Keeps the best model (and per-stage best, by reward within the stage) by an <see cref="IProgressRanking"/>.</summary>
public sealed class BestModelKeeper(RunFolder? folder, IProgressRanking ranking) : IStateful
{
    readonly SortedDictionary<int, float> _bestRewardByStage = new();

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
        bool stageBest = !reading.Stage.IsNone && (!_bestRewardByStage.TryGetValue(stage, out float reward) || reading.Reward > reward);
        if (!best && !stageBest) return false;
        var model = Folder is null ? null : export();
        if (best)
        {
            Best = reading;
            if (model is not null) Folder!.WriteModel(RunFolder.Best, model);
        }
        if (stageBest)
        {
            _bestRewardByStage[stage] = reading.Reward;
            if (model is not null) Folder!.WriteModel(RunFolder.BestOfStage(stage), model);
        }
        return best;
    }

    public void Save(StateWriter w)
    {
        if (Best is { } best)
        {
            w.Floats("best_reward", [best.Reward]);
            w.Ints("best_stage", [best.Stage.Index, best.FromEvaluation ? 1 : 0]);
        }
        var stages = new int[_bestRewardByStage.Count];
        var rewards = new float[_bestRewardByStage.Count];
        int i = 0;
        foreach (var (stage, reward) in _bestRewardByStage) (stages[i], rewards[i++]) = (stage, reward);
        w.Ints("stages", stages);
        w.Floats("stage_rewards", rewards);
    }

    public void Load(StateReader r)
    {
        Best = null;
        _bestRewardByStage.Clear();
        if (r.Has("best_reward"))
        {
            var stage = r.Ints("best_stage");
            Best = new ProgressReading(r.Floats("best_reward")[0], new Curriculum.StageRef(stage[0]), stage[1] != 0);
        }
        var stages = r.Ints("stages");
        var rewards = r.Floats("stage_rewards");
        for (int i = 0; i < stages.Length && i < rewards.Length; i++) _bestRewardByStage[stages[i]] = rewards[i];
    }
}
