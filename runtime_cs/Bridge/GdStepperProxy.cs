using System;
using System.Collections.Generic;
using Godot;

namespace GodotRL.Bridge;

/// <summary>
/// The GDScript agent group: the GDScript stepper (created by the first GDScript agent, found under
/// <c>RLContract.Meta.GdStepper</c>) driven from C#, one <c>Call</c> per phase per tick for every GDScript agent,
/// never one per agent. Each call returns a packed Array the GDScript side reuses; this proxy reads each column
/// once into the stepper's typed buffers (columns by <see cref="CloseSlot"/>, <see cref="DecisionSlot"/>,
/// <see cref="RecordSlot"/>; metric names resolved through <c>KeyIndex.ResolveMetric</c>, cached by name).
/// </summary>
internal sealed class GdStepperProxy : IAgentGroup
{
    GdStepperProxy(Node stepper) => throw new NotImplementedException();

    /// <summary>Null when no GDScript agent has registered.</summary>
    public static GdStepperProxy? Find() => throw new NotImplementedException();

    /// <summary>The C# stepper drives it from now on; the GDScript stepper stops ticking itself.</summary>
    public void TakeOver() => throw new NotImplementedException();
    public IReadOnlyList<IAgent> Agents => throw new NotImplementedException();
    /// <summary>Phase 1: <c>close_all()</c>.</summary>
    public void CloseAll(ClosedSteps into) => throw new NotImplementedException();
    /// <summary>Phase 2a: <c>begin_all()</c> (reset, param draw, <c>_on_episode_begin</c>, observe).</summary>
    public void BeginAll(DecisionRequests into) => throw new NotImplementedException();
    /// <summary>Phase 2b: <c>apply_actions()</c>, actions concatenated in <c>DecisionSlot.Agents</c> order.</summary>
    public void ApplyActions(ReadOnlySpan<float> actions) => throw new NotImplementedException();
    /// <summary>Phase 2c: <c>end_all()</c>.</summary>
    public void EndAll() => throw new NotImplementedException();
    /// <summary><c>take_records()</c>.</summary>
    public void TakeRecords(RecordedMetrics into) => throw new NotImplementedException();
}
