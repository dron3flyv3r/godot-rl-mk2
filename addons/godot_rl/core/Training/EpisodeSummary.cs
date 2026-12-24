using System;
using GodotRL.Curriculum;
using GodotRL.Keys;
using GodotRL.State;

namespace GodotRL.Training;

/// <summary>
/// The record every producer makes and every consumer reads unchanged. <see cref="Sources"/> is valid during
/// the call only. Workers ship summaries to the learner with <see cref="Write"/>/<see cref="Read"/>; the learner tags
/// each with the <see cref="Worker"/> it came from.
/// </summary>
public readonly record struct EpisodeSummary(int Agent, float Reward, int Length, EpisodeResult Result,
    StageRef Stage, TableVersion TableVersion, ReadOnlyMemory<SourceTotal> Sources)
{
    /// <summary>
    /// The worker process whose agent played the episode (its id, from 1); 0 when it was played in this process. A
    /// worker's <see cref="Agent"/> ids are its own, so a worker and an agent together name the agent in a run.
    /// </summary>
    public int Worker { get; init; }

    const string Counts = "counts";
    const string RewardKey = "reward";
    const string SourceNames = "source_names";
    const string SourceTotals = "source_totals";

    /// <summary>What <paramref name="source"/> paid in the episode; 0 when it paid nothing.</summary>
    public float TotalOf(RewardSource source)
    {
        float sum = 0f;
        foreach (var (paid, total) in Sources.Span)
            if (paid.Equals(source)) sum += total;
        return sum;
    }

    public void Write(StateWriter w)
    {
        ArgumentNullException.ThrowIfNull(w);
        w.Ints(Counts, [Agent, Length, (int)Result, Stage.Index, TableVersion.ToWire()]);
        w.Floats(RewardKey, [Reward]);
        var sources = Sources.Span;
        var names = new string[sources.Length];
        var totals = new float[sources.Length];
        for (int i = 0; i < sources.Length; i++) (names[i], totals[i]) = (sources[i].Source.Name, sources[i].Total);
        w.Text(SourceNames, string.Join('\n', names));
        w.Floats(SourceTotals, totals);
    }

    /// <summary>Sources resolve through <c>KeyIndex.ResolveRewardSource</c>; the result owns its sources array.</summary>
    public static EpisodeSummary Read(StateReader r)
    {
        ArgumentNullException.ThrowIfNull(r);
        var counts = r.Ints(Counts);
        if (counts.Length != 5)
        {
            r.Diagnostics.Error(StateReader.SizeMismatch, Counts, $"{counts.Length} counts are saved, 5 are expected.");
            return default;
        }
        var reward = r.Floats(RewardKey);
        string names = r.Text(SourceNames);
        var totals = r.Floats(SourceTotals);
        var sources = new SourceTotal[totals.Length];
        if (sources.Length > 0)
        {
            var split = names.Split('\n');
            for (int i = 0; i < sources.Length && i < split.Length; i++)
                sources[i] = new SourceTotal(KeyIndex.ResolveRewardSource(split[i]), totals[i]);
        }
        return new EpisodeSummary(counts[0], reward.Length == 1 ? reward[0] : 0f, counts[1], (EpisodeResult)counts[2],
            new StageRef(counts[3]), TableVersion.FromWire(counts[4]), sources);
    }
}
