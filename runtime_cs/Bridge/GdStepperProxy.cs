using System;
using Godot;

namespace GodotRL.Bridge;

/// <summary>
/// The GDScript stepper (created by the first GDScript agent, found under <c>RLContract.Meta.GdStepper</c>) driven
/// from C#: one <c>Call</c> per phase per tick for every GDScript agent, never one per agent. Each call returns a
/// packed Array the GDScript side reuses; C# reads each column once.
/// </summary>
internal sealed class GdStepperProxy
{
    GdStepperProxy(Node stepper) => throw new NotImplementedException();

    /// <summary>Null when no GDScript agent has registered.</summary>
    public static GdStepperProxy? Find() => throw new NotImplementedException();

    /// <summary>The C# stepper drives it from now on; the GDScript stepper stops ticking itself.</summary>
    public void TakeOver() => throw new NotImplementedException();
    /// <summary>Phase 1: every agent closes its step. Columns: <see cref="CloseSlot"/>.</summary>
    public Godot.Collections.Array CloseAll() => throw new NotImplementedException();
    /// <summary>Phase 2a: begins (reset, param draw, <c>_on_episode_begin</c>), observes; locally decided agents act. Columns: <see cref="DecisionSlot"/>.</summary>
    public Godot.Collections.Array BeginAll() => throw new NotImplementedException();
    /// <summary>Phase 2b: actions in agent units, concatenated in <c>DecisionSlot.Agents</c> order.</summary>
    public void ApplyActions(ReadOnlySpan<float> actions) => throw new NotImplementedException();
    /// <summary>Phase 2c: <c>_on_actions()</c>, step counts, max-steps truncation.</summary>
    public void EndAll() => throw new NotImplementedException();
    /// <summary>Game metrics since the last call. Columns: <see cref="RecordSlot"/>.</summary>
    public Godot.Collections.Array TakeRecords() => throw new NotImplementedException();
}
