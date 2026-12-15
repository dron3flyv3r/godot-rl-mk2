using System;
using System.Collections.Generic;
using Godot;
using GodotRL.Bridge;
using GodotRL.State;
using GodotRL.Training;

namespace GodotRL.Academy;

/// <summary>Scope over tick rate, time scale and max physics steps; disposing restores them.</summary>
internal sealed class EngineSpeed
{
    public IDisposable Apply(float scale) => throw new NotImplementedException();
}

/// <summary>
/// The agents under the Academy's root, read from every live group (<see cref="AgentGroups.Live"/>, each group's
/// <see cref="IAgentGroup.Agents"/>) whatever language they are written in; tracks departures.
/// </summary>
internal sealed class AgentRegistry
{
    public void Scan(Node root) => throw new NotImplementedException();
    public IReadOnlyList<IAgent> Agents => throw new NotImplementedException();
}

/// <summary>
/// One <see cref="TrainingSession"/> per behavior (built for any number; the sample has one); the Ended policy. Two
/// different behavior resources with one name are <c>behavior.duplicate_name</c>. Each module's components (from
/// its <see cref="RunSetup"/>) go only into the sessions of that module's behaviors. Per tick it polls every session
/// through the run's <see cref="IUpdateRoute"/> (<see cref="LocalRoute"/>: update when ready, the update itself on
/// a worker thread), never deciding locally how steps reach a trainer.
/// </summary>
internal sealed class SessionSet
{
    public IReadOnlyList<TrainingSession> Sessions => throw new NotImplementedException();
    public IUpdateRoute Route => throw new NotImplementedException();
    public void Poll() => throw new NotImplementedException();
}

/// <summary>
/// The run-level state tree (<c>modules/&lt;name&gt;</c> children from <see cref="RunSetup.State"/>): written to
/// <c>RunFolder.RunState</c> whenever a session writes a checkpoint (an internal callback's <c>OnCheckpoint</c>),
/// loaded on resume after every module's <c>ConfigureRun</c>.
/// </summary>
internal sealed class RunState
{
    public StateTree Tree => throw new NotImplementedException();
    public StateTree ForModule(RLAcademyModule module) => throw new NotImplementedException();
    public void Write(string path) => throw new NotImplementedException();
    public bool TryLoad(string path, Diagnostics.DiagnosticList diagnostics) => throw new NotImplementedException();
}
