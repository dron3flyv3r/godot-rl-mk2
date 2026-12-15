using System;
using System.Collections.Generic;
using Godot;
using GodotRL.Bridge;
using GodotRL.Training;

namespace GodotRL.Bridge;

/// <summary>
/// Drives every registered agent in two phases per physics tick (close all, then begin/decide/end), after all
/// game code (priority <see cref="Priority"/>), through their <see cref="IAgentGroup"/>s only: the GDScript group
/// (<see cref="GdStepperProxy"/>) and any other group an agent brings (the C# twin's). Per tick: every group's
/// <c>CloseAll</c> into one <see cref="ClosedSteps"/>, steps to each behavior's session; every group's
/// <c>BeginAll</c> into one <see cref="DecisionRequests"/>, one <c>DecisionBatch</c> per behavior to its
/// <see cref="IDecider"/>, each group's action rows back through <c>ApplyActions</c>; every group's <c>EndAll</c>;
/// every group's <c>TakeRecords</c> to <c>TrainingSession.Record</c>.
/// </summary>
internal sealed partial class AgentStepper : Node
{
    public const int Priority = 1_000_000_000;

    public AgentStepper() => ProcessPhysicsPriority = Priority;

    public void Claim(IAgent agent, IDecider decider) => throw new NotImplementedException();
    public void Release(IAgent agent) => throw new NotImplementedException();
    public IReadOnlyList<IAgent> Agents => throw new NotImplementedException();
    /// <summary>The distinct groups of the claimed agents, in first-claim order.</summary>
    public IReadOnlyList<IAgentGroup> Groups => throw new NotImplementedException();

    /// <summary>One tick for every claimed agent.</summary>
    public void Tick() => throw new NotImplementedException();
}
