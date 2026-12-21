using System.Globalization;
using GodotRL.Data;
using GodotRL.Diagnostics;

namespace GodotRL.Algorithms;

/// <summary>
/// The update size of a trainer whose store is a <see cref="Rollout"/>: Steps per update, the floor and how it is set,
/// the active agents and the steps an update uses. The first time the floor raises the size above Steps per update a
/// trainer that updates reports <see cref="StepFloor.RaisesUpdate"/> once, for the scene check and the Output; a worker,
/// which only counts its own agents, does not.
/// </summary>
internal sealed class RolloutUpdateSize(Rollout store, ActiveAgents agents, StepFloorMode mode, string behavior, bool updates) : IUpdateSize
{
    bool _noted = !updates;

    public int StepsPerUpdate => store.StepsPerUpdate;
    public StepFloorMode FloorMode => mode;
    public int MinStepsPerAgent => store.MinStepsPerAgent;
    public int Agents => agents.Count;
    public int UsedPerUpdate => store.UpdateSize(agents.Count);

    /// <summary>Reports the raise once, as soon as it happens; cheap otherwise (called every decision).</summary>
    public void NoteWhenRaised()
    {
        if (_noted) return;
        int used = UsedPerUpdate;
        if (used <= StepsPerUpdate) return;
        _noted = true;
        RLLog.Report(new Diagnostic(Severity.Info, StepFloor.RaisesUpdate, behavior, string.Format(CultureInfo.InvariantCulture,
            "{0:N0} agents × floor {1:N0} = {2:N0} steps per update, more than Steps per update ({3:N0}).",
            Agents, MinStepsPerAgent, used, StepsPerUpdate)));
    }
}
