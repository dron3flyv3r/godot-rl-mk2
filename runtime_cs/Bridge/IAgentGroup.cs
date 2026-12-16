using System;
using System.Collections.Generic;

namespace GodotRL.Bridge;

/// <summary>
/// The agents of one language, ticked together: <see cref="AgentStepper.Tick"/> calls each group once per phase per
/// tick and never sees a single agent's tick. <see cref="GdStepperProxy"/> is the GDScript group; the C# agent twin
/// adds its own group as a new file. Agent indices in the buffers are the group's (<see cref="IAgent.GroupIndex"/>):
/// the groups append to one shared buffer in turn, and the stepper notes the span each group appended (the counts
/// before and after its call), so every entry is read against the group that wrote it. A group reports only its
/// external agents (<see cref="IAgent.IsExternal"/>) in the phase buffers.
/// </summary>
internal interface IAgentGroup
{
    /// <summary>Changes whenever an agent joins or leaves the group; group indices hold while it stays the same.</summary>
    int Version { get; }
    /// <summary>The group's live agents.</summary>
    IReadOnlyList<IAgent> Agents { get; }
    /// <summary>The agent with this group index; null when it left.</summary>
    IAgent? AgentAt(int groupIndex);
    /// <summary>The C# stepper ticks the group from now on; its agents stop ticking themselves.</summary>
    void TakeOver();
    /// <summary>The group ticks itself again.</summary>
    void GiveBack();
    /// <summary>Phase 1: every agent closes its step; appends the external agents' closed steps to <paramref name="into"/>.</summary>
    void CloseAll(ClosedSteps into);
    /// <summary>Phase 2a: begins and observes; locally decided agents act. Appends the externally decided ones.</summary>
    void BeginAll(DecisionRequests into);
    /// <summary>Phase 2b: action rows in agent units, in the order this group appended its decision requests.</summary>
    void ApplyActions(ReadOnlySpan<float> actions);
    /// <summary>Phase 2c: <c>_on_actions()</c> and step counts.</summary>
    void EndAll();
    /// <summary>Game metrics recorded since the last call; appends to <paramref name="into"/>.</summary>
    void TakeRecords(RecordedMetrics into);
}
