using System;
using GodotRL.Curriculum;
using GodotRL.Keys;
using GodotRL.State;

namespace GodotRL.Training;

/// <summary>One reward source's total over an episode.</summary>
public readonly record struct SourceTotal(RewardSource Source, float Total);

/// <summary>
/// The record every producer makes and every consumer reads unchanged. <see cref="Sources"/> is valid during
/// the call only. Workers ship summaries to the learner with <see cref="Write"/>/<see cref="Read"/>.
/// </summary>
public readonly record struct EpisodeSummary(int Agent, float Reward, int Length, EpisodeResult Result,
    StageRef Stage, TableVersion TableVersion, ReadOnlyMemory<SourceTotal> Sources)
{
    const string Counts = "counts";
    const string RewardKey = "reward";
    const string SourceNames = "source_names";
    const string SourceTotals = "source_totals";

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

/// <summary>A ring of recent episodes with running sums.</summary>
public sealed class EpisodeWindow
{
    readonly float[] _rewards;
    readonly int[] _lengths;
    readonly EpisodeResult[] _results;
    int _next;
    double _rewardSum, _lengthSum;
    int _successes, _failures;

    public EpisodeWindow(int capacity)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(capacity, 1);
        _rewards = new float[capacity];
        _lengths = new int[capacity];
        _results = new EpisodeResult[capacity];
    }

    public int Count { get; private set; }
    public int Capacity => _rewards.Length;
    public bool Full => Count == Capacity;

    public void Add(in EpisodeSummary e)
    {
        if (Full) Forget(_next);
        _rewards[_next] = e.Reward;
        _lengths[_next] = e.Length;
        _results[_next] = e.Result;
        _rewardSum += e.Reward;
        _lengthSum += e.Length;
        Tally(e.Result, +1);
        _next = (_next + 1) % Capacity;
        if (!Full) Count++;
    }

    /// <summary>0 when empty.</summary>
    public float MeanReward => Count == 0 ? 0f : (float)(_rewardSum / Count);
    /// <summary>0 when empty.</summary>
    public float MeanLength => Count == 0 ? 0f : (float)(_lengthSum / Count);

    /// <summary>Share of episodes with <paramref name="result"/>.</summary>
    public float Rate(EpisodeResult result)
    {
        if (Count == 0) return 0f;
        int matching = result switch
        {
            EpisodeResult.Success => _successes,
            EpisodeResult.Failure => _failures,
            _ => Count - _successes - _failures,
        };
        return (float)matching / Count;
    }

    public void Clear()
    {
        Count = 0;
        _next = 0;
        _rewardSum = _lengthSum = 0;
        _successes = _failures = 0;
    }

    void Forget(int slot)
    {
        _rewardSum -= _rewards[slot];
        _lengthSum -= _lengths[slot];
        Tally(_results[slot], -1);
    }

    void Tally(EpisodeResult result, int by)
    {
        if (result == EpisodeResult.Success) _successes += by;
        else if (result == EpisodeResult.Failure) _failures += by;
    }

    /// <summary>The episodes oldest first, so a loaded window sums in the same order.</summary>
    internal void Save(StateWriter w)
    {
        var rewards = new float[Count];
        var lengthsAndResults = new int[Count * 2];
        int oldest = Full ? _next : 0;
        for (int i = 0; i < Count; i++)
        {
            int slot = (oldest + i) % Capacity;
            rewards[i] = _rewards[slot];
            lengthsAndResults[2 * i] = _lengths[slot];
            lengthsAndResults[2 * i + 1] = (int)_results[slot];
        }
        w.Floats("rewards", rewards);
        w.Ints("lengths_results", lengthsAndResults);
    }

    /// <summary>Keeps the newest episodes when the saved window was larger.</summary>
    internal void Load(StateReader r)
    {
        Clear();
        var rewards = r.Floats("rewards");
        var lengthsAndResults = r.Ints("lengths_results");
        int count = Math.Min(rewards.Length, lengthsAndResults.Length / 2);
        for (int i = Math.Max(0, count - Capacity); i < count; i++)
            Add(new EpisodeSummary(0, rewards[i], lengthsAndResults[2 * i], (EpisodeResult)lengthsAndResults[2 * i + 1],
                StageRef.None, TableVersion.None, default));
    }
}

/// <summary>A progress reading: the reward the run is judged by, and the stage it came from.</summary>
public readonly record struct ProgressReading(float Reward, StageRef Stage, bool FromEvaluation);

/// <summary>Single-answer contract: which of two readings is better (best model, curriculum stage-then-reward).</summary>
[Exclusive("rank models", ExclusiveScope.Behavior)]
public interface IProgressRanking
{
    bool IsBetter(in ProgressReading candidate, in ProgressReading best);
}

/// <summary>Result of an evaluation run.</summary>
public readonly record struct EvaluationResult(int Episodes, float MeanReward, float MeanLength, int PolicyVersion);

/// <summary>Plays evaluation episodes with a frozen policy. Seam: the core session never needs one.</summary>
public interface IEvaluationRunner
{
    void Start(State.PolicySnapshot snapshot, int episodes);
    void Cancel();
}
