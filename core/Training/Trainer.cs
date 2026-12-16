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
    /// <summary>
    /// Ends steps without a new decision: each row closes its agent's open step with <c>Reward</c>, <c>Outcome</c>
    /// (terminated or truncated, never continued) and <c>FinalObservation</c>, so a step still trains when its agent
    /// leaves or waits before it decides again. The agent's next decision starts a new episode. Same rows as
    /// <see cref="IDecider.Decide"/>; <c>Observation</c>, <c>Mask</c> and <c>Action</c> are not read.
    /// </summary>
    void EndSteps(DecisionBatch steps);
    void RemoveAgent(int agentId);
    long TotalSteps { get; }
    int UpdateCount { get; }
    PolicySignature Signature { get; }
    PolicySnapshot Snapshot();
    /// <summary>The policy as a model file; <paramref name="metadata"/> goes into its header (a session's <c>OnExport</c> keys).</summary>
    ModelFile Export(ModelLevel level = ModelLevel.Final, IReadOnlyDictionary<string, string>? metadata = null);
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
    public string Describe()
    {
        string what = Kind switch
        {
            FinishKind.Completed => "completed",
            FinishKind.StopCondition => "stopped",
            FinishKind.StoppedByUser => "stopped by the user",
            FinishKind.Failed => "failed",
            FinishKind.Diverged => "diverged",
            _ => "preflight failed",
        };
        if (By is not null && Kind != FinishKind.StoppedByUser) what += " by " + By;
        return Detail.Length > 0 ? what + ": " + Detail : what;
    }
}

/// <summary>The policy of a session, live or detached: snapshot, export, signature.</summary>
public sealed class TrainedPolicy
{
    ITrainer? _trainer;
    ModelFile? _model;
    PolicySnapshot? _snapshot;
    PolicySignature _signature;

    internal TrainedPolicy(ITrainer trainer)
    {
        _trainer = trainer;
        _signature = trainer.Signature;
    }

    public PolicySignature Signature => _trainer?.Signature ?? _signature;
    public bool IsDetached => _trainer is null;
    public PolicySnapshot Snapshot() => _trainer?.Snapshot() ?? _snapshot!;

    /// <summary>A detached policy holds its final model only.</summary>
    public ModelFile Export(ModelLevel level = ModelLevel.Final) =>
        _trainer?.Export(level)
        ?? (level == ModelLevel.Final ? _model! : throw new InvalidOperationException("A detached policy keeps its final model only."));

    /// <summary>Exports and writes the model file.</summary>
    public void Export(string path) => Export().Write(path);

    /// <summary>Exports, runs <see cref="ModelExport.Verify"/>, keeps model and snapshot; the trainer may then be disposed.</summary>
    public void Detach()
    {
        if (_trainer is not { } trainer) return;
        var model = trainer.Export(ModelLevel.Final);
        if (trainer.Get<Policies.PolicyModel>() is { } policy)
        {
            var report = ModelExport.Verify(model, policy, new VerifyCases());
            if (!report.Passed) throw new DiagnosticException(report.Diagnostics);
        }
        _model = model;
        _snapshot = trainer.Snapshot();
        _signature = trainer.Signature;
        _trainer = null;
    }
}

/// <summary>
/// Plays a loaded model through the inference runtime (one <see cref="Inference.PolicyAgent"/> per row id). Writes
/// action rows in agent units, as a trainer does.
/// </summary>
public sealed class PolicyDecider : IDecider
{
    readonly Inference.Policy _policy;
    readonly ActMode _mode;
    readonly Dictionary<int, Inference.PolicyAgent> _agents = new();

    public PolicyDecider(Inference.Policy policy, ActMode mode = default)
    {
        ArgumentNullException.ThrowIfNull(policy);
        _policy = policy;
        _mode = mode == default ? ActMode.Deterministic : mode;
    }

    public void Decide(DecisionBatch batch)
    {
        ArgumentNullException.ThrowIfNull(batch);
        var rows = batch.Rows;
        var spec = rows.Spec;
        bool masked = spec.Has(Std.Columns.Mask) && spec.WidthOf(Std.Columns.Mask) > 0;
        bool starts = spec.Has(Std.Columns.Start);
        for (int r = 0; r < rows.Count; r++)
        {
            var agent = AgentFor(rows.At(Std.Columns.Agent, r));
            if (starts && rows.At(Std.Columns.Start, r) != 0) agent.ResetMemory();
            agent.Act(rows.Row(Std.Columns.Observation, r), masked ? rows.Row(Std.Columns.Mask, r) : default)
                 .CopyTo(rows.Row(Std.Columns.Action, r));
        }
    }

    Inference.PolicyAgent AgentFor(int id)
    {
        if (!_agents.TryGetValue(id, out var agent))
        {
            agent = new Inference.PolicyAgent(_policy, new Rng((ulong)id + 1)) { Mode = _mode };
            _agents[id] = agent;
        }
        return agent;
    }
}
