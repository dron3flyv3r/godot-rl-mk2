using System;
using GodotRL.Curriculum;
using GodotRL.Keys;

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
    public void Write(State.StateWriter w) => throw new NotImplementedException();
    /// <summary>Sources resolve through <c>KeyIndex.ResolveRewardSource</c>; the result owns its sources array.</summary>
    public static EpisodeSummary Read(State.StateReader r) => throw new NotImplementedException();
}

/// <summary>A ring of recent episodes with running sums.</summary>
public sealed class EpisodeWindow
{
    public EpisodeWindow(int capacity) => throw new NotImplementedException();
    public int Count => throw new NotImplementedException();
    public int Capacity => throw new NotImplementedException();
    public bool Full => Count == Capacity;
    public void Add(in EpisodeSummary e) => throw new NotImplementedException();
    public float MeanReward => throw new NotImplementedException();
    public float MeanLength => throw new NotImplementedException();
    /// <summary>Share of episodes with <paramref name="result"/>.</summary>
    public float Rate(EpisodeResult result) => throw new NotImplementedException();
    public void Clear() => throw new NotImplementedException();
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
