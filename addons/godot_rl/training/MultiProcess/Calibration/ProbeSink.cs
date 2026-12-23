using System;
using System.Collections.Generic;
using GodotRL.Actions;
using GodotRL.Bridge;
using GodotRL.Curriculum;
using GodotRL.Distributed.Calibration;
using GodotRL.Keys;
using GodotRL.Policies;
using GodotRL.Training;

namespace GodotRL.MultiProcess.Calibration;

/// <summary>
/// A session's agent sink in a calibration trial, while the <see cref="CopyProbe"/> runs: every decision gets its
/// <see cref="ScriptedActions"/> instead of the policy's, an agent of copy 0 adds the decision to its track (the reward since
/// its last decision and what it observes), and the session sees nothing. Once the probe is done the inner sink takes over;
/// an agent's steps reach it only from its first decision by the policy, so the session never gets a step it did not start.
/// </summary>
internal sealed class ProbeSink : IAgentSink
{
    readonly IAgentSink _inner;
    readonly CopyProbe _probe;
    readonly AgentStepper _stepper;
    readonly ActionLayout _layout;
    readonly float[] _stored;
    readonly List<ProbeState> _states = new();
    readonly List<IAgent> _claimed = new();

    public ProbeSink(IAgentSink inner, CopyProbe probe, TrainingSession session, AgentStepper stepper)
    {
        _inner = inner;
        _probe = probe;
        _stepper = stepper;
        _layout = (session.Trainer?.Get<PolicyModel>() ?? throw new ArgumentException("The session has no trainer.", nameof(session))).Actions;
        _stored = new float[_layout.ValueSize];
    }

    public AgentShape Shape => _inner.Shape;

    public void StepClosed(int agent, float reward, StepOutcome outcome, ReadOnlySpan<float> finalObservation)
    {
        var state = StateOf(agent);
        if (state.HandedOver) _inner.StepClosed(agent, reward, outcome, finalObservation);
        else if (!_probe.IsDone) state.Reward += reward;
    }

    public void ClosePhaseDone()
    {
        _probe.CountTick();
        if (_probe.IsDone) _inner.ClosePhaseDone();
    }

    public void EpisodeEnded(in EpisodeSummary episode)
    {
        if (_probe.IsDone) _inner.EpisodeEnded(episode);
    }

    public void Decide(DecisionRows rows)
    {
        if (_probe.IsDone)
        {
            for (int row = 0; row < rows.Count; row++) StateOf(rows.AgentAt(row)).HandedOver = true;
            _inner.Decide(rows);
            return;
        }
        for (int row = 0; row < rows.Count; row++) Script(rows, row);
    }

    public void Record(int agent, Metric metric, float value, TableVersion version)
    {
        if (_probe.IsDone) _inner.Record(agent, metric, value, version);
    }

    public void Departed(int agent)
    {
        var state = StateOf(agent);
        if (state.HandedOver) _inner.Departed(agent);
        _states[agent] = new ProbeState();
    }

    void Script(DecisionRows rows, int row)
    {
        int agent = rows.AgentAt(row);
        var state = StateOf(agent);
        var probed = state.Agent ??= Identify(agent);
        ScriptedActions.Fill(_layout, probed.Key, state.Decisions++, rows.Mask(row), _stored, rows.Action(row));
        probed.Track?.Add(state.Reward, rows.Observation(row));
        state.Reward = 0f;
    }

    ProbeState StateOf(int agent)
    {
        while (_states.Count <= agent) _states.Add(new ProbeState());
        return _states[agent];
    }

    /// <summary>The probe's view of the agent the stepper gave this sink's id <paramref name="agent"/>.</summary>
    ProbedAgent Identify(int agent)
    {
        _claimed.Clear();
        _stepper.AgentsOf(this, _claimed);
        foreach (var claimed in _claimed)
            if (_stepper.IdOf(claimed) == agent) return _probe.Of(claimed);
        return new ProbedAgent((ulong)agent, null);
    }

    /// <summary>One agent id's probe state: who it is, its decisions and reward so far, and whether the inner sink has it.</summary>
    sealed class ProbeState
    {
        public ProbedAgent? Agent;
        public int Decisions;
        public float Reward;
        public bool HandedOver;
    }
}
