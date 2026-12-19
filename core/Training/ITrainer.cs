using System;
using System.Collections.Generic;
using GodotRL.Algorithms;
using GodotRL.Data;
using GodotRL.Diagnostics;
using GodotRL.Keys;
using GodotRL.Models;
using GodotRL.State;

namespace GodotRL.Training;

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
    /// <summary>
    /// <see cref="TakeSteps"/> into a table the caller keeps (its count is set), so a worker that ships steps every round
    /// allocates nothing; by default it copies a new table's rows.
    /// </summary>
    void TakeSteps(StepTable into)
    {
        ArgumentNullException.ThrowIfNull(into);
        var taken = TakeSteps();
        into.Clear();
        into.Append(taken);
    }
    void AddSteps(StepTable steps);
    int PendingSteps { get; }
    int StepsPerUpdate { get; }
    KnobControl<T>? TryKnob<T>(Knob<T> knob) where T : unmanaged, IComparable<T>;
    LossGroup? TryLossGroup(LossGroupKey key) => null;
    void Check(DiagnosticList diagnostics) { }
    T? Get<T>() where T : class => this as T;
}
