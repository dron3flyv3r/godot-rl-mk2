using System;
using System.Collections.Generic;
using Godot;
using GodotRL.Bridge;
using GodotRL.Training;

namespace GodotRL.Academy;

/// <summary>Scope over tick rate, time scale and max physics steps; disposing restores them.</summary>
internal sealed class EngineSpeed
{
    public IDisposable Apply(float scale) => throw new NotImplementedException();
}

/// <summary>Finds agents (nodes with <c>_rl_core()</c>), wraps them, tracks departures.</summary>
internal sealed class AgentRegistry
{
    public void Scan(Node root) => throw new NotImplementedException();
    public IReadOnlyList<IAgent> Agents => throw new NotImplementedException();
}

/// <summary>
/// One <see cref="TrainingSession"/> per behavior (built for any number; the sample has one); the async update;
/// the Ended policy. Two different behavior resources with one name are <c>behavior.duplicate_name</c>.
/// </summary>
internal sealed class SessionSet
{
    public IReadOnlyList<TrainingSession> Sessions => throw new NotImplementedException();
    public void Poll() => throw new NotImplementedException();
}
