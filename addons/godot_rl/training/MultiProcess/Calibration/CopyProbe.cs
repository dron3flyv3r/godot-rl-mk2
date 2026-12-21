using System.Collections.Generic;
using Godot;
using GodotRL.Bridge;
using GodotRL.Distributed.Calibration;

namespace GodotRL.MultiProcess.Calibration;

/// <summary>
/// The isolation probe of a calibration trial process (<see cref="ICopyProbe"/>): for the first
/// <see cref="CalibrationSettings.IsolationTicks"/> physics ticks every training agent acts by <see cref="ScriptedActions"/>
/// (through a <see cref="ProbeSink"/> around each session's sink), and each agent in copy 0 of an arena copies node
/// (<see cref="ArenaCopiesNode"/>) is followed in the <see cref="Trace"/>. An agent is known by its scene path, which is the
/// same in every process that runs the scene, so the learner can lay the trace of a one-copy worker over a many-copy one.
/// </summary>
internal sealed class CopyProbe(CalibrationSettings settings) : ICopyProbe
{
    readonly Dictionary<IAgent, ProbedAgent> _agents = new();
    ulong _lastFrame = ulong.MaxValue;
    int _ticks;
    bool _done;

    public CopyTrace Trace { get; } = new();
    public bool IsDone => _done;

    public void Stop()
    {
        if (_done) return;
        _done = true;
        Trace.Ticks = _ticks;
        Trace.Complete = false;
    }

    /// <summary>Once per tick from every sink's close phase (the first call of a physics frame counts it); ends the probe after its ticks.</summary>
    public void CountTick()
    {
        if (_done) return;
        ulong frame = Engine.GetPhysicsFrames();
        if (frame == _lastFrame) return;
        _lastFrame = frame;
        if (++_ticks < settings.IsolationTicks) return;
        _done = true;
        Trace.Ticks = _ticks;
        Trace.Complete = true;
    }

    /// <summary>How the probe knows <paramref name="agent"/>: its action key and, when it is in a copy 0, its track.</summary>
    public ProbedAgent Of(IAgent agent)
    {
        if (_agents.TryGetValue(agent, out var known)) return known;
        var body = agent.Body;
        var probed = new ProbedAgent(ScriptedActions.KeyOf(body.GetPath().ToString()), TrackOf(body));
        _agents[agent] = probed;
        return probed;
    }

    CopyTrack? TrackOf(Node body)
    {
        if (ArenaCopiesNode.Above(body) is not { } copies) return null;
        if (copies.CopyOf(body, out var root) != 0 || root is null) return null;
        return Trace.Follow(copies.Node.GetPath().ToString(), root.GetPathTo(body).ToString());
    }
}
