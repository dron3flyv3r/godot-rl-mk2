using System;
using System.Collections.Generic;
using Godot;
using GodotRL.Bridge;
using GodotRL.Training;

namespace GodotRL.Bridge;

/// <summary>
/// Drives every registered agent in two phases per physics tick (close all, then begin/decide/end), after all
/// game code (priority <see cref="Priority"/>). GDScript agents go through <see cref="GdStepperProxy"/> in
/// batches; decisions go to each behavior's <see cref="IDecider"/> as one <c>DecisionBatch</c>.
/// </summary>
internal sealed partial class AgentStepper : Node
{
    public const int Priority = 1_000_000_000;

    public AgentStepper() => ProcessPhysicsPriority = Priority;

    public void Claim(IAgent agent, IDecider decider) => throw new NotImplementedException();
    public void Release(IAgent agent) => throw new NotImplementedException();
    public IReadOnlyList<IAgent> Agents => throw new NotImplementedException();

    /// <summary>One tick for every claimed agent.</summary>
    public void Tick() => throw new NotImplementedException();
}
