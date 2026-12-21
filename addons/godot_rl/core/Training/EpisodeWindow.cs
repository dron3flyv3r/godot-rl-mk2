using System;
using GodotRL.Curriculum;
using GodotRL.State;

namespace GodotRL.Training;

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
