using System;
using Godot;
using GodotRL.Actions;
using GodotRL.Bridge;
using GodotRL.Observations;

namespace GodotRL.Agents;

/// <summary>One agent as the stepper drives it, whatever language it is written in.</summary>
internal interface IAgent
{
    Node Body { get; }
    BehaviorRef Behavior { get; }
    ObservationSpec Observation { get; }
    ActionSpec Actions { get; }
    /// <summary>Phase 1 of a tick: close the previous step (reward, outcome) for every agent first.</summary>
    void TickClose();
    /// <summary>Phase 2: begin (resets), decide, end.</summary>
    void TickBegin();
    void TickEnd();
    /// <summary>The packed decision Array (slots: <see cref="DecisionSlot"/>).</summary>
    Godot.Collections.Array Decision();
    void SetActionValues(ReadOnlySpan<float> values);
    bool IsExternal { get; }
}

/// <summary>A GDScript agent, reached through <c>_rl_core()</c> and the contract's names only.</summary>
internal sealed class GdAgentProxy : IAgent
{
    public GdAgentProxy(Node body, GodotObject core) => throw new NotImplementedException();

    public Node Body => throw new NotImplementedException();
    public BehaviorRef Behavior => throw new NotImplementedException();
    public ObservationSpec Observation => throw new NotImplementedException();
    public ActionSpec Actions => throw new NotImplementedException();
    public void TickClose() => throw new NotImplementedException();
    public void TickBegin() => throw new NotImplementedException();
    public void TickEnd() => throw new NotImplementedException();
    public Godot.Collections.Array Decision() => throw new NotImplementedException();
    public void SetActionValues(ReadOnlySpan<float> values) => throw new NotImplementedException();
    public bool IsExternal => throw new NotImplementedException();

    /// <summary>The proxy for a node with <c>_rl_core()</c>; null when it has none.</summary>
    public static GdAgentProxy? Of(Node node) => throw new NotImplementedException();
}
