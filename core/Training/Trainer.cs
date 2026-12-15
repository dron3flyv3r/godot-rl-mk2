using System;
using System.Collections.Generic;
using GodotRL.Actions;
using GodotRL.Algorithms;
using GodotRL.Data;
using GodotRL.Devices;
using GodotRL.Diagnostics;
using GodotRL.Distributed;
using GodotRL.Keys;
using GodotRL.Models;
using GodotRL.NN.Graphs;
using GodotRL.Observations;
using GodotRL.Seeding;
using GodotRL.State;

namespace GodotRL.Training;

/// <summary>Picks actions for a decision batch: reads observation and mask rows, writes action rows.</summary>
public interface IDecider
{
    void Decide(DecisionBatch batch);
}

/// <summary>What a session trains. <see cref="Algorithm"/> is one; anything else implements this directly.</summary>
public interface ITrainer : IDecider, IDisposable
{
    bool ReadyToUpdate { get; }
    /// <summary>Runs on a worker thread; no <see cref="IDecider.Decide"/> overlaps it.</summary>
    UpdateInfo Update();
    void RemoveAgent(int agentId);
    long TotalSteps { get; }
    int UpdateCount { get; }
    PolicySignature Signature { get; }
    PolicySnapshot Snapshot();
    ModelFile Export(ModelLevel level = ModelLevel.Final);
    StateTree State { get; }
    void Load(PolicySnapshot snapshot);
    StepTable TakeSteps();
    void AddSteps(StepTable steps);
    int PendingSteps { get; }
    int StepsPerUpdate { get; }
    KnobControl<T>? TryKnob<T>(Knob<T> knob) where T : unmanaged, IComparable<T>;
    LossGroup? TryLossGroup(LossGroupKey key) => null;
    void Check(DiagnosticList diagnostics) { }
    T? Get<T>() where T : class => this as T;
}

/// <summary>Builds a trainer. <see cref="Config.AlgorithmConfig"/> implements it.</summary>
public interface ITrainerFactory
{
    ITrainer Create(TrainerContext context);
}

/// <summary>What a trainer is built against.</summary>
public sealed record TrainerContext(ObservationSpec Observation, ActionSpec Actions, SeedSequence Seeds)
{
    public string Behavior { get; init; } = "";
    public ProcessRole Role { get; init; } = ProcessRole.Local;
    public Device Device { get; init; } = Device.Current;
    public IReadOnlyList<StepTransform> Transforms { get; init; } = [];
    /// <summary>The behavior's compiled network; null = the config's default template.</summary>
    public NetworkGraph? Network { get; init; }
    /// <summary>Run length (null = no budget); the source of <see cref="Config.TrainingClock"/>.</summary>
    public long? TotalSteps { get; init; }
}

/// <summary>A batch of environments stepped together, Godot-free (tests, headless research).</summary>
public interface IVectorEnv
{
    int Count { get; }
    ObservationSpec Observation { get; }
    ActionSpec Actions { get; }
    void Reset(long seed, Span<float> observations);
    /// <summary>
    /// Steps every env; an env whose episode ended resets itself and writes the new episode's first observation.
    /// <paramref name="finalObservations"/> gets the last observation of every ended episode (terminated or
    /// truncated), at the env's row.
    /// </summary>
    void Step(ReadOnlySpan<float> actions, Span<float> observations, Span<float> rewards,
              Span<StepOutcome> outcomes, Span<float> finalObservations);
    void WriteMasks(Span<byte> masks) => masks.Fill(1);
    /// <summary>
    /// Task parameters per episode (a curriculum). Called once before the first <see cref="Reset"/> when the session
    /// has a curriculum; the env calls <see cref="EpisodeParams.Draw"/> at each of its resets, before it writes the
    /// episode's first observation. Default: ignored (the env has no parameters).
    /// </summary>
    void UseParams(EpisodeParams parameters) { }
    /// <summary>Adds result and sources to an ended episode (the loop adds the draw's stage and table version).</summary>
    EpisodeSummary Annotate(int env, in EpisodeSummary episode) => episode;
}

/// <summary>One update's result: counts and its metric frame (reused; valid during the call).</summary>
public readonly record struct UpdateInfo(int Update, long TotalSteps, int StepsUsed, MetricFrame Metrics);

/// <summary>A run's outcome.</summary>
public sealed record TrainResult(TrainedPolicy Policy, FinishReason Finish, long Steps,
                                 IReadOnlyList<(Metric Metric, float Value)> FinalMetrics);

/// <summary>Why a run ended, and who ended it.</summary>
public sealed record FinishReason(FinishKind Kind, string Detail = "", string? By = null, string? ByType = null)
{
    public static readonly DiagnosticCode CallbackFailed = new("training.callback_failed");

    /// <summary>The one FinishKind to RunStatus mapping.</summary>
    public RunStatus Status => Kind switch
    {
        FinishKind.Completed or FinishKind.StopCondition => RunStatus.Finished,
        FinishKind.StoppedByUser => RunStatus.Stopped,
        _ => RunStatus.Failed,
    };

    /// <summary>"stopped by StopAtReward: reached reward 0.95 (target 0.9)".</summary>
    public string Describe() => throw new NotImplementedException();
}

/// <summary>The policy of a session, live or detached: snapshot, export, signature.</summary>
public sealed class TrainedPolicy
{
    internal TrainedPolicy(ITrainer trainer) => throw new NotImplementedException();

    public PolicySignature Signature => throw new NotImplementedException();
    public bool IsDetached => throw new NotImplementedException();
    public PolicySnapshot Snapshot() => throw new NotImplementedException();
    public ModelFile Export(ModelLevel level = ModelLevel.Final) => throw new NotImplementedException();
    /// <summary>Exports and writes the model file.</summary>
    public void Export(string path) => throw new NotImplementedException();
    /// <summary>Exports, runs <see cref="ModelExport.Verify"/>, keeps model and snapshot; the trainer may then be disposed.</summary>
    public void Detach() => throw new NotImplementedException();
}

/// <summary>Plays a loaded model through the inference runtime (one <see cref="Inference.PolicyAgent"/> per row id).</summary>
public sealed class PolicyDecider : IDecider
{
    public PolicyDecider(Inference.Policy policy, ActMode mode = default) => throw new NotImplementedException();
    public void Decide(DecisionBatch batch) => throw new NotImplementedException();
}
