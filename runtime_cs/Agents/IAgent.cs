using System;
using Godot;
using GodotRL.Actions;
using GodotRL.Bridge;
using GodotRL.Observations;

namespace GodotRL.Bridge;

/// <summary>One agent as the Academy sees it, whatever language it is written in: its node, behavior and specs.</summary>
internal interface IAgent
{
    Node Body { get; }
    BehaviorRef Behavior { get; }
    ObservationSpec Observation { get; }
    ActionSpec Actions { get; }
    bool IsExternal { get; }
}

/// <summary>
/// A GDScript agent: identity and specs, read once at registration through <c>_rl_core()</c> and the
/// contract's <c>Core</c> names. GDScript agents tick in batches through <see cref="GdStepperProxy"/>.
/// </summary>
internal sealed class GdAgentProxy : IAgent
{
    public GdAgentProxy(Node body, GodotObject core, int stepperIndex) => throw new NotImplementedException();

    public Node Body => throw new NotImplementedException();
    public BehaviorRef Behavior => throw new NotImplementedException();
    /// <summary>From <c>observation_spec()</c>: <c>{size, names, tensors: [{name, shape}]}</c>.</summary>
    public ObservationSpec Observation => throw new NotImplementedException();
    /// <summary>
    /// From <c>action_spec()</c>; a branch's optional <c>"head"</c> id resolves here through
    /// <c>Catalog&lt;ActionHeadKind&gt;.Get</c> (the wire boundary).
    /// </summary>
    public ActionSpec Actions => throw new NotImplementedException();
    public bool IsExternal => throw new NotImplementedException();
    /// <summary>The agent's index in the GDScript stepper's columns.</summary>
    public int StepperIndex => throw new NotImplementedException();

    /// <summary>The proxy for a node with <c>_rl_core()</c>; null when it has none.</summary>
    public static GdAgentProxy? Of(Node node, int stepperIndex) => throw new NotImplementedException();
}
